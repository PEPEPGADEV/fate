using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// What C_OP_RenderModels needs from a model, in Source model space (game units, X forward, Z up).
    /// The view implements it over an imported Unity model.
    /// </summary>
    public interface IParticleModel
    {
        /// <summary>Source-space hitboxes, bind pose and render mesh for model-bound particles.</summary>
        ParticleModelGeometry Geometry { get; }
        /// <summary>Sequence names, in the model's order (VRF ModelElements.SequenceNames).</summary>
        IReadOnlyList<string> Sequences { get; }
        bool IsLooping(int sequence);
        /// <summary>Frame intervals of one cycle (VRF AnimationBase.CycleFrames).</summary>
        float CycleFrames(int sequence);
        /// <summary>Seconds of one cycle (VRF AnimationBase.CycleDuration).</summary>
        float CycleDuration(int sequence);
        /// <summary>Has skinned meshes (or animation-driven flexes) and sequences to play.</summary>
        bool CanAnimate { get; }
        /// <summary>The model info's translucent flags.</summary>
        bool IsTranslucent { get; }
        /// <summary>Centre of the mesh bounds, for m_bCenterOffset.</summary>
        Vector3 BoundsCenter { get; }
        /// <summary>Material group (skin) names.</summary>
        IReadOnlyList<string> MaterialGroups { get; }
        int MeshGroupCount { get; }
        ulong DefaultMeshGroupMask { get; }
        /// <summary>Each body group's choices, as mesh group indices.</summary>
        IReadOnlyList<int[]> BodyGroups { get; }
        /// <summary>
        /// The named attachment in model space with the model posed at <paramref name="time"/> seconds into
        /// <paramref name="sequence"/> (-1: rest pose): rows forward, left, up, then the origin.
        /// </summary>
        bool TryAttachment(string name, int sequence, float time, out Matrix4x4 modelSpace);
    }

    /// <summary>
    /// The object a control point is bound to (VRF IParticleModelObject: the entity showing the model),
    /// as the model initializers read it. The view implements it over a live model instance;
    /// the evaluated pose includes hidden renderers and current animation blending.
    /// </summary>
    public interface IParticleModelObject
    {
        IParticleModel Model { get; }
        Matrix4x4 Transform { get; }
        void GetBonePose(Matrix4x4[] pose);
        /// <summary>Largest axis scale of its transform (VRF Transform.MaxAxisScale).</summary>
        float Scale { get; }
        /// <summary>Index of the sequence it plays among the model's sequences, -1 for none.</summary>
        int SequenceIndex { get; }
        /// <summary>How fast it plays that sequence, 1 at authored speed, 0 when paused.</summary>
        float SequenceRate { get; }
    }

    public enum RenderModelSubModelFieldType
    {
        SUBMODEL_AS_BODYGROUP_SUBMODEL, SUBMODEL_AS_MESHGROUP_INDEX, SUBMODEL_AS_MESHGROUP_MASK, SUBMODEL_IGNORED_USE_MODEL_DEFAULT,
    }

    /// <summary>One model drawn on one particle.</summary>
    public struct ModelInstance
    {
        public IParticleModel Model;
        /// <summary>Model space to world, Source space.</summary>
        public Matrix4x4 Transform;
        public Vector3 Tint;
        public float Alpha;
        public int Skin;
        public ulong MeshGroupMask;
        /// <summary>The sequence it is posed in, -1 for none (rest pose).</summary>
        public int Sequence;
        /// <summary>Seconds into <see cref="Sequence"/>.</summary>
        public float Time;
        /// <summary>Where its m_MaterialVars values start in the caller's materialVars buffer.</summary>
        public int MaterialVarStart;
        /// <summary>The particle it is drawn on, for control points bound to particle models.</summary>
        public int ParticleIndex;
        /// <summary>False when m_flRenderFilter hides the mesh; control points still bind to the pose.</summary>
        public bool Visible;
    }

    /// <summary>
    /// C_OP_RenderModels (VRF RenderModels): each particle draws the model its model input's control point
    /// carries or one picked from the list, placed, turned and scaled by the particle, tinted by its colour,
    /// and posed in a sequence when animated. The view draws the instances <see cref="Fill"/> returns.
    /// </summary>
    public sealed class RenderModels : FunctionRenderer
    {
        readonly List<(string Path, float Weight)> list = new List<(string, float)>();
        readonly List<IParticleModel> models = new List<IParticleModel>();
        public IReadOnlyList<IParticleModel> ResolvedModels => models;
        int authoredModelCount;
        float totalWeight;
        readonly int modelInputControlPoint = -1;
        internal int ModelInputControlPoint => modelInputControlPoint;
        internal override int ScaleControlPoint => modelScaleControlPoint;

        readonly bool ignoreNormal, orientZ, ignoreRadius, localScale, suppressTint, centerOffset;
        readonly int modelScaleControlPoint, skinCp;
        readonly VectorInput localOffset, localRotation, componentScale;
        readonly FloatInput manualModelSelection, skin, renderFilter, animationRate;
        /// <summary>m_hOverrideMaterial, or null.</summary>
        public readonly string OverrideMaterial;
        public readonly bool OverrideTranslucentMaterials;
        public readonly int Lod;
        public readonly bool DisableShadows;
        readonly Field bodyGroupField, subModelField, animationScaleField, animationField, manualFrameField;
        readonly RenderModelSubModelFieldType subModelFieldType;
        readonly bool animatedAuthored, scaleAnimationRate, forceLoopingAnimation, resetAnimationOnStop, manualAnimationFrame;
        readonly bool doNotDrawInParticlePass, drawInterleavedAuthored;
        readonly string sequenceName, activityName;
        /// <summary>m_MaterialVars: material variable names, each read from a particle field.</summary>
        public readonly List<(string Name, Field Field)> MaterialVars = new List<(string, Field)>();
        /// <summary>m_szRenderAttribute's dynamic combo, or null.</summary>
        public readonly (string Name, byte Value)? RenderAttributeCombo;

        bool animated, drawInterleaved, posedWhenNotAnimated;
        public bool DrawInterleaved => drawInterleaved;
        (int SeqIndex, int StandFallback)[] authoredSequences = Array.Empty<(int, int)>();

        sealed class SystemState : IReusableState
        {
            public int Column = -1;
            public bool PosedForAlpha;
            public readonly List<IParticleModel> InputModels = new List<IParticleModel>();
            public readonly List<(int SeqIndex, int StandFallback)> InputModelSequences = new List<(int, int)>();
            public readonly Dictionary<IParticleModel, int> InputModelMap = new Dictionary<IParticleModel, int>();
            public readonly List<float> MaterialVarValues = new List<float>();
            public void Reset()
            {
                Column = -1;
                PosedForAlpha = false;
                InputModels.Clear();
                InputModelSequences.Clear();
                InputModelMap.Clear();
                MaterialVarValues.Clear();
            }
        }

        internal override void InitState(ParticleSystem s) => s.State<SystemState>(this);

        public RenderModels(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            if (!OnlyRenderInEffectsBloomPass && !OnlyRenderInEffectsWaterPass)
            {
                if (kv.SubOrNull("m_modelInput") is Kv input)
                {
                    // shortcut: named-value and entity-handle model inputs are not read (VRF TODO too).
                    if (input.Str("m_nType", "PM_TYPE_INVALID") == "PM_TYPE_CONTROL_POINT")
                        modelInputControlPoint = input.Int("m_nControlPoint", -1);
                    input.Ignore("m_NamedValue", "named-value model inputs are not read (VRF TODO)");
                }
                else
                {
                    modelInputControlPoint = kv.Int("m_nModelCP", -1);
                }
                foreach (var o in kv.List("m_ModelList"))
                {
                    var entry = new Kv(o as Dictionary<string, object>);
                    var path = entry.Str("m_model");
                    list.Add((string.IsNullOrEmpty(path) ? null : path.ToLowerInvariant(), entry.Float("m_flRelativeProbabilityOfSpawn", 1f)));
                }
            }
            else
            {
                kv.Ignore("m_modelInput", "bloom/water-only model pass is skipped");
                kv.Ignore("m_ModelList", "bloom/water-only model pass is skipped");
                kv.Ignore("m_nModelCP", "bloom/water-only model pass is skipped");
            }

            ignoreNormal = kv.Bool("m_bIgnoreNormal");
            orientZ = kv.Bool("m_bOrientZ");
            ignoreRadius = kv.Bool("m_bIgnoreRadius");
            localScale = kv.Bool("m_bLocalScale");
            suppressTint = kv.Bool("m_bSuppressTint");
            centerOffset = kv.Bool("m_bCenterOffset");
            modelScaleControlPoint = kv.Int("m_nModelScaleCP", -1);
            skinCp = kv.Int("m_nSkinCP", -1);
            localOffset = kv.VectorInput("m_vecLocalOffset", Vector3.Zero);
            localRotation = kv.VectorInput("m_vecLocalRotation", Vector3.Zero);
            componentScale = kv.VectorInput("m_vecComponentScale", Vector3.One);
            manualModelSelection = kv.FloatInput("m_flManualModelSelection", -1f);
            skin = kv.FloatInput("m_nSkin", 0f);
            OverrideTranslucentMaterials = kv.Bool("m_bOverrideTranslucentMaterials", true);
            var material = kv.Str("m_hOverrideMaterial");
            OverrideMaterial = string.IsNullOrEmpty(material) ? null : material.ToLowerInvariant();
            renderFilter = kv.FloatInput("m_flRenderFilter", 1f);
            Lod = kv.Int("m_nLOD", -1);

            bodyGroupField = kv.Field("m_nBodyGroupField", Field.SequenceNumber);
            subModelField = kv.Field("m_nSubModelField", Field.ScratchFloat);
            bool useRawMeshGroup = kv.Bool("m_bUseRawMeshGroup");
            subModelFieldType = kv.Has("m_nSubModelFieldType")
                ? kv.Enum("m_nSubModelFieldType", RenderModelSubModelFieldType.SUBMODEL_AS_BODYGROUP_SUBMODEL)
                : useRawMeshGroup ? RenderModelSubModelFieldType.SUBMODEL_AS_MESHGROUP_MASK : RenderModelSubModelFieldType.SUBMODEL_AS_BODYGROUP_SUBMODEL;

            animatedAuthored = kv.Bool("m_bAnimated");
            animationRate = kv.FloatInput("m_flAnimationRate", 30f);
            scaleAnimationRate = kv.Bool("m_bScaleAnimationRate");
            forceLoopingAnimation = kv.Bool("m_bForceLoopingAnimation");
            resetAnimationOnStop = kv.Bool("m_bResetAnimOnStop");
            manualAnimationFrame = kv.Bool("m_bManualAnimFrame");
            animationScaleField = kv.Field("m_nAnimationScaleField", Field.TrailLength);
            animationField = kv.Field("m_nAnimationField", Field.SecondSequenceNumber);
            manualFrameField = kv.Field("m_nManualFrameField", Field.CreationTime);
            sequenceName = kv.Str("m_SequenceName", "");
            activityName = kv.Str("m_ActivityName", "");
            doNotDrawInParticlePass = kv.Bool("m_bDoNotDrawInParticlePass");
            drawInterleavedAuthored = kv.Bool("m_bForceDrawInterlevedWithSiblings");
            RenderAttributeCombo = ParseRenderAttributeCombo(kv.Str("m_szRenderAttribute", ""));

            // Beyond VRF, which has nowhere to put a per-particle material value: the view sets them per instance.
            foreach (var o in kv.List("m_MaterialVars"))
            {
                var v = new Kv(o as Dictionary<string, object>);
                MaterialVars.Add((v.Str("m_strVariable", ""), v.Field("m_nVariableField", Field.Position)));
            }

            DisableShadows = kv.Bool("m_bDisableShadows");
            kv.Ignore("m_bAcceptsDecals", "no decals in this game");
            kv.Ignore("m_bAllowApproximateTransforms", "only saves updating a model that barely moved");
            kv.Ignore("m_EconSlotName", "Dota econ cosmetic slot not used");

            Resolve(_ => null);
        }

        /// <summary>
        /// Binds the model list to loaded models (VRF loads them when the renderer is made); a path the
        /// loader cannot find stays empty and is never picked. Called by the view's library.
        /// </summary>
        public void Resolve(Func<string, IParticleModel> load)
        {
            models.Clear();
            totalWeight = 0f;
            foreach (var (path, weight) in list)
            {
                var model = path != null ? load(path) : null;
                models.Add(model);
                if (model != null && weight > 0f) totalWeight += weight;
            }
            authoredModelCount = models.Count;
            authoredSequences = new (int, int)[authoredModelCount];
            for (int i = 0; i < authoredModelCount; i++) authoredSequences[i] = CacheSequences(models[i]);

            animated = animatedAuthored;
            drawInterleaved = drawInterleavedAuthored;
            bool anyAnimatable = false, anyTranslucent = false;
            foreach (var m in models)
            {
                if (m == null) continue;
                anyAnimatable |= m.CanAnimate && m.Sequences.Count > 0;
                anyTranslucent |= m.IsTranslucent;
            }
            // Without a model that can be animated or a model input, nothing is posed or drawn interleaved;
            // otherwise a translucent model is always drawn interleaved with the renderer's siblings.
            if (modelInputControlPoint < 0 && !anyAnimatable) { animated = false; drawInterleaved = false; }
            else if (!doNotDrawInParticlePass && anyTranslucent) drawInterleaved = true;
            posedWhenNotAnimated = !doNotDrawInParticlePass
                && (drawInterleaved || OnlyRenderInEffectsBloomPass || OnlyRenderInEffectsWaterPass || VisibilityScalesWithView);
        }

        /// <summary>The model paths of m_ModelList (for the importer's coverage report).</summary>
        public IEnumerable<string> ModelPaths { get { foreach (var (p, _) in list) if (p != null) yield return p; } }

        static (string, byte)? ParseRenderAttributeCombo(string attribute)
        {
            var parts = attribute.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !parts[0].StartsWith("D_", StringComparison.Ordinal)) return null;
            if (!int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value)) return null;
            return (parts[0], (byte)Math.Clamp(value, 0, 255));
        }

        // shortcut: water and bloom effects-pass renderers draw nowhere (this game has neither pass).
        public override bool UsesControlPointModel => modelInputControlPoint >= 0;

        public bool Draws(ParticleSystem s) =>
            s.Particles.Count > 0 && !OnlyRenderInEffectsWaterPass && !OnlyRenderInEffectsBloomPass && Strength(s) > 0f;

        /// <summary>VRF InitializeParticles: each new particle picks its model once, kept for its life.</summary>
        public override void InitializeParticles(ParticleSystem s, int first)
        {
            if (authoredModelCount == 0 && modelInputControlPoint < 0) return;
            var b = s.Particles;
            var st = s.State<SystemState>(this);
            if (st.Column < 0) st.Column = b.AddColumn(-1f);
            var column = b.Column(st.Column);
            if (!manualModelSelection.IsPerParticle)
            {
                int constManual = (int)manualModelSelection.Eval(s);
                for (int i = first; i < b.Count; i++) column[i] = PickModel(constManual, s, st);
                return;
            }
            // The selection is evaluated for every new particle before any pick draws.
            var manual = PMath.IntScratch(b.Count - first);
            for (int i = first; i < b.Count; i++) manual[i - first] = (int)manualModelSelection.Eval(s, i);
            for (int i = first; i < b.Count; i++) column[i] = PickModel(manual[i - first], s, st);
        }

        int PickModel(int manual, ParticleSystem s, SystemState st)
        {
            if (modelInputControlPoint >= 0)
            {
                ref readonly var cp = ref s.ControlPointRef(modelInputControlPoint);
                var input = cp.ModelObject?.Model ?? cp.Model;
                if (input != null) return InputModelIndex(st, input);
            }
            if ((uint)manual < (uint)authoredModelCount) return models[manual] != null ? manual : -1;
            if (totalWeight <= 0f) return -1;
            float pick = s.Random.Next01() * totalWeight;
            int picked = -1;
            for (int i = 0; i < authoredModelCount; i++)
            {
                if (models[i] == null || list[i].Weight <= 0f) continue;
                picked = i;
                pick -= list[i].Weight;
                if (pick <= 0f) break;
            }
            return picked;
        }

        static int IndexOfSequence(IReadOnlyList<string> names, string target)
        {
            for (int n = 0; n < names.Count; n++) if (names[n] == target) return n;
            return -1;
        }

        (int SeqIndex, int StandFallback) CacheSequences(IParticleModel model)
        {
            if (model == null) return (-1, -1);
            var names = model.Sequences;
            if (names.Count == 0) return (-1, -1);
            int seqIdx = sequenceName.Length > 0 ? IndexOfSequence(names, sequenceName) : -1;
            int stand = activityName == "ACT_DOTA_IDLE" ? IndexOfSequence(names, "stand") : -1;
            return (seqIdx, stand >= 0 ? stand : 0);
        }

        int InputModelIndex(SystemState st, IParticleModel model)
        {
            if (!st.InputModelMap.TryGetValue(model, out int index))
            {
                index = st.InputModels.Count;
                st.InputModelMap.Add(model, index);
                st.InputModels.Add(model);
                st.InputModelSequences.Add(CacheSequences(model));
            }
            return authoredModelCount + index;
        }

        IParticleModel ResolveModel(SystemState st, int index, out (int SeqIndex, int StandFallback) seqCache)
        {
            if ((uint)index < (uint)authoredModelCount) { seqCache = authoredSequences[index]; return models[index]; }
            int inputIndex = index - authoredModelCount;
            if ((uint)inputIndex < (uint)st.InputModels.Count) { seqCache = st.InputModelSequences[inputIndex]; return st.InputModels[inputIndex]; }
            seqCache = (-1, -1);
            return null;
        }

        /// <summary>VRF Act: one instance per particle that has a model, in particle order.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<ModelInstance> into) =>
            Fill(s, ctx, into, s.State<SystemState>(this).MaterialVarValues);

        /// <summary>VRF Act: one instance per particle that has a model, writing MaterialVars into <paramref name="materialVars"/> if non-null.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<ModelInstance> into, List<float> materialVars)
        {
            into.Clear();
            materialVars?.Clear();
            var st = s.State<SystemState>(this);
            if ((authoredModelCount == 0 && st.InputModels.Count == 0) || st.Column < 0) return;
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;
            var column = b.Column(st.Column);
            var scales = EvaluateScales(s, ctx, false);
            var cpScale = modelScaleControlPoint >= 0 ? s.ControlPointRef(modelScaleControlPoint).Position : Vector3.One;
            int cpSkin = skinCp >= 0 ? (int)s.ControlPointRef(skinCp).Position.X : 0;
            bool skinPer = skinCp < 0 && skin.IsPerParticle;
            int constSkin = skinCp >= 0 ? cpSkin : (skinPer ? 0 : (int)skin.Eval(s));
            bool rotPer = localRotation.IsPerParticle, scalePer = componentScale.IsPerParticle;
            bool offPer = localOffset.IsPerParticle, filterPer = renderFilter.IsPerParticle;
            var constRot = rotPer ? Vector3.Zero : localRotation.Eval(s);
            var constCompScale = scalePer ? Vector3.One : componentScale.Eval(s) * cpScale;
            var constOff = offPer ? Vector3.Zero : localOffset.Eval(s);
            bool constVisible = filterPer || renderFilter.Eval(s) >= 1f;
            var colors = b.TryVectors(Field.Color); var cColor = b.ConstantVectors[(int)Field.Color];
            var radii = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
            var alphas = b.TryFloats(Field.Alpha); float cAlpha = b.ConstantFloats[(int)Field.Alpha];
            var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
            var normals = b.TryVectors(Field.Normal); var cNormal = b.ConstantVectors[(int)Field.Normal];
            var yaws = b.TryFloats(Field.Yaw); float cYaw = b.ConstantFloats[(int)Field.Yaw];
            var pitches = b.TryFloats(Field.Pitch); float cPitch = b.ConstantFloats[(int)Field.Pitch];
            var rolls = b.TryFloats(Field.Roll); float cRoll = b.ConstantFloats[(int)Field.Roll];
            bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
            var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
            float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;
            var created = b.TryFloats(Field.CreationTime); float cCreated = b.ConstantFloats[(int)Field.CreationTime];
            bool hasAnimField = IsReadable(animationField);
            var animArr = hasAnimField ? b.TryFloats(animationField) : null;
            float cAnim = hasAnimField ? b.ConstantFloats[(int)animationField] : -1f;
            bool hasManualFrame = manualAnimationFrame && IsReadable(manualFrameField);
            var manualFrameArr = hasManualFrame ? b.TryFloats(manualFrameField) : null;
            float cManualFrame = hasManualFrame ? b.ConstantFloats[(int)manualFrameField] : 0f;
            bool hasAnimScale = scaleAnimationRate && IsReadable(animationScaleField);
            var animScaleArr = hasAnimScale ? b.TryFloats(animationScaleField) : null;
            float cAnimScale = hasAnimScale ? b.ConstantFloats[(int)animationScaleField] : 1f;
            bool hasSubModel = IsReadable(subModelField);
            var subModelArr = hasSubModel ? b.TryFloats(subModelField) : null;
            float cSubModel = hasSubModel ? b.ConstantFloats[(int)subModelField] : 1f;
            bool hasBodyGroup = IsReadable(bodyGroupField);
            var bodyGroupArr = hasBodyGroup ? b.TryFloats(bodyGroupField) : null;
            float cBodyGroup = hasBodyGroup ? b.ConstantFloats[(int)bodyGroupField] : 0f;

            bool posed = animated || posedWhenNotAnimated || st.PosedForAlpha;
            bool animRatePer = posed && animationRate.IsPerParticle;
            float constAnimRate = posed && !animRatePer ? animationRate.Eval(s) : 0f;
            // A particle below full alpha poses the models from the next frame on (only the first four are tested).
            if (!st.PosedForAlpha)
                for (int i = 0; i < Math.Min(count, 4); i++)
                    if ((alphas != null ? alphas[i] : cAlpha) * (alpha2Arr != null ? alpha2Arr[i] : cAlpha2) * scales.Alpha < 1f) { st.PosedForAlpha = true; break; }

            for (int i = 0; i < count; i++)
            {
                var model = ResolveModel(st, (int)column[i], out var seqCache);
                if (model == null) continue;

                int skinIndex = skinPer ? (int)skin.Eval(s, i) : constSkin;
                var rotation = rotPer ? localRotation.Eval(s, i) : constRot;
                float radius = radii != null ? radii[i] : cRadius;
                var scale = (scalePer ? componentScale.Eval(s, i) * cpScale : constCompScale)
                    * (ignoreRadius ? 1f : Math.Max(PMath.FloatEpsilon, radius * scales.Radius));
                var offset = offPer ? localOffset.Eval(s, i) : constOff;
                var pColor = colors != null ? colors[i] : cColor;
                float pAlpha = alphas != null ? alphas[i] : cAlpha;
                float pAlpha2 = alpha2Arr != null ? alpha2Arr[i] : cAlpha2;
                // The alpha scale applies twice: once with the particle's alpha and again in the blend.
                float alpha = BlendColor(pColor, pAlpha, pAlpha2, scales, scales.Alpha).W;
                // The tint is truncated to bytes without a clamp, so a channel past 1 wraps around.
                var tint = ColorBlend.Apply(ColorBlendType, ColorBlend.ToWrappedBytes(pColor, 0f), scales.Color);
                tint = new Vector4(MathF.Round(tint.X), MathF.Round(tint.Y), MathF.Round(tint.Z), 0f);
                float subModel = subModelArr != null ? subModelArr[i] : cSubModel;
                int bodyGroup = bodyGroupArr != null ? (int)bodyGroupArr[i] : (int)cBodyGroup;

                var instance = new ModelInstance
                {
                    Model = model,
                    Transform = ParticleTransform(model, pos != null ? pos[i] : cPos, normals != null ? normals[i] : cNormal,
                        pitches != null ? pitches[i] : cPitch, yaws != null ? yaws[i] : cYaw, (rolls != null ? rolls[i] : cRoll) * scales.Roll,
                        rotation, scale, offset),
                    Tint = suppressTint ? Vector3.One : new Vector3(tint.X, tint.Y, tint.Z) / 255f,
                    Alpha = alpha,
                    Skin = (uint)skinIndex < (uint)model.MaterialGroups.Count ? skinIndex : 0,
                    MeshGroupMask = SelectMeshGroups(model, subModel, bodyGroup, hasBodyGroup),
                    Sequence = -1,
                    MaterialVarStart = materialVars?.Count ?? 0,
                    ParticleIndex = i,
                    Visible = filterPer ? renderFilter.Eval(s, i) >= 1f : constVisible,
                };
                if (posed)
                {
                    instance.Sequence = FindSequence(model, seqCache, hasAnimField, animArr, cAnim, i);
                    if (instance.Sequence >= 0)
                    {
                        float pAge = s.Age - (created != null ? created[i] : cCreated);
                        float rawTime = hasManualFrame ? (manualFrameArr != null ? manualFrameArr[i] : cManualFrame)
                            : resetAnimationOnStop && s.InEndCap ? s.Age - s.EndCapStart : pAge;
                        float animScale = hasAnimScale ? (animScaleArr != null ? animScaleArr[i] : cAnimScale) : 1f;
                        float rate = animRatePer ? animationRate.Eval(s, i) : constAnimRate;
                        instance.Time = PoseTime(model, instance.Sequence, rawTime, hasManualFrame, animScale, rate);
                    }
                }
                if (materialVars != null)
                    for (int v = 0; v < MaterialVars.Count; v++)
                    {
                        var field = MaterialVars[v].Field;
                        if (!Fields.IsScalar(field)) { materialVars.Add(0f); continue; }
                        var arr = b.TryFloats(field);
                        materialVars.Add(arr != null ? arr[i] : b.ConstantFloats[(int)field]);
                    }
                into.Add(instance);
            }
        }

        /// <summary>
        /// VRF PlaybackTimeAndRate and Animate: the manual frame at rate one, or the particle's age at the
        /// animation rate (scaled by the rate scale field), from the end cap start when resetting on stop;
        /// a looping (or force-looped) sequence keeps the fraction of its cycle, others hold the ends.
        /// </summary>
        float PoseTime(IParticleModel model, int sequence, float time, bool isManualFrame, float animScale, float rate)
        {
            if (isManualFrame) rate = 1f;
            else if (scaleAnimationRate) rate *= animScale;
            float intervals = model.CycleFrames(sequence);
            float cycle = intervals > 0f ? time * rate / intervals : 0f;
            if (forceLoopingAnimation || model.IsLooping(sequence))
            {
                cycle -= MathF.Truncate(cycle);
                if (cycle < 0f || float.IsNaN(cycle)) cycle = 0f;
            }
            else cycle = Math.Clamp(cycle, 0f, 1f);
            return cycle * model.CycleDuration(sequence);
        }

        /// <summary>VRF FindSequence: the named one, else the one the animation field numbers (first when out of range).</summary>
        static int FindSequence(IParticleModel model, (int SeqIndex, int StandFallback) seqCache,
            bool hasAnimField, float[] animArr, float cAnim, int i)
        {
            if (seqCache.SeqIndex >= 0) return seqCache.SeqIndex;
            int seqCount = model.Sequences.Count;
            if (seqCount == 0) return -1;
            int sequence = hasAnimField ? (int)(animArr != null ? animArr[i] : cAnim) : -1;
            if ((uint)sequence < (uint)seqCount) return sequence;
            return seqCache.StandFallback;
        }

        static bool IsReadable(Field f) => f != Field.NoneDisabled && Fields.IsScalar(f);

        /// <summary>VRF SelectMeshGroups.</summary>
        ulong SelectMeshGroups(IParticleModel model, float subModel, int bodyGroup, bool hasBodyGroup)
        {
            ulong mask = model.DefaultMeshGroupMask;
            switch (subModelFieldType)
            {
                case RenderModelSubModelFieldType.SUBMODEL_AS_BODYGROUP_SUBMODEL:
                    if (hasBodyGroup) mask = WithBodyGroupChoice(mask, model, bodyGroup, (int)subModel);
                    break;
                case RenderModelSubModelFieldType.SUBMODEL_AS_MESHGROUP_INDEX:
                    mask = WithMeshGroup(mask, model, (int)subModel);
                    break;
                case RenderModelSubModelFieldType.SUBMODEL_AS_MESHGROUP_MASK:
                    mask = float.IsFinite(subModel) && subModel >= 0f ? (ulong)subModel : 0UL;
                    break;
            }
            return mask;
        }

        static ulong WithBodyGroupChoice(ulong mask, IParticleModel model, int bodyGroup, int choice)
        {
            if ((uint)bodyGroup >= (uint)model.BodyGroups.Count) return mask;
            var group = model.BodyGroups[bodyGroup];
            if ((uint)choice >= (uint)group.Length) return mask;
            return WithChoice(mask, group, group[choice]);
        }

        static ulong WithMeshGroup(ulong mask, IParticleModel model, int meshGroup)
        {
            if ((uint)meshGroup >= (uint)model.MeshGroupCount) return mask;
            var bodyGroups = model.BodyGroups;
            for (int b = 0; b < bodyGroups.Count; b++)
            {
                var group = bodyGroups[b];
                for (int g = 0; g < group.Length; g++)
                    if (group[g] == meshGroup) return WithChoice(mask, group, meshGroup);
            }
            return mask;
        }

        static ulong WithChoice(ulong mask, int[] group, int meshGroup)
        {
            for (int i = 0; i < group.Length; i++)
            {
                int g = group[i];
                if ((uint)g < 64) mask &= ~(1UL << g);
            }
            if ((uint)meshGroup < 64) mask |= 1UL << meshGroup;
            return mask;
        }

        /// <summary>
        /// VRF ParticleTransform: the local offset (less the bounds centre when centred), the scale, the
        /// authored rotation and the particle's angles, turned into the frame the normal gives unless
        /// ignored, then moved to the particle. A local scale applies along the model's own axes.
        /// </summary>
        Matrix4x4 ParticleTransform(IParticleModel model, Vector3 position, Vector3 normal, float pitch, float yaw, float roll,
            Vector3 rotation, Vector3 scale, Vector3 offset)
        {
            bool hasRot = rotation != Vector3.Zero;
            bool hasEuler = pitch != 0f || yaw != 0f || roll != 0f;
            bool hasScale = scale != Vector3.One;
            Matrix4x4 m;
            if (hasRot || hasEuler)
            {
                m = hasRot && hasEuler ? PMath.EulerMatrix(rotation) * EulerRadians(pitch, yaw, roll)
                    : hasRot ? PMath.EulerMatrix(rotation)
                    : EulerRadians(pitch, yaw, roll);
                if (hasScale)
                {
                    var scaling = Matrix4x4.CreateScale(scale);
                    m = localScale ? scaling * m : m * scaling;
                }
            }
            else
            {
                m = hasScale ? Matrix4x4.CreateScale(scale) : Matrix4x4.Identity;
            }
            if (!ignoreNormal)
            {
                var basis = NormalBasis(normal, orientZ);
                m = (hasRot || hasEuler || hasScale) ? m * basis : basis;
            }
            if (centerOffset) offset -= model.BoundsCenter;
            if (offset != Vector3.Zero) m.Translation = Vector3.TransformNormal(offset, m);
            m.Translation += position;
            return m;
        }

        static Matrix4x4 EulerRadians(float pitch, float yaw, float roll)
        {
            bool hasR = roll != 0f, hasP = pitch != 0f, hasY = yaw != 0f;
            var m = hasR ? Matrix4x4.CreateRotationX(roll) : Matrix4x4.Identity;
            if (hasP) m = hasR ? m * Matrix4x4.CreateRotationY(pitch) : Matrix4x4.CreateRotationY(pitch);
            if (hasY) m = (hasR || hasP) ? m * Matrix4x4.CreateRotationZ(yaw) : Matrix4x4.CreateRotationZ(yaw);
            return m;
        }

        /// <summary>VRF NormalBasis: the normal becomes forward, or up when oriented on Z.</summary>
        static Matrix4x4 NormalBasis(Vector3 normal, bool orientZ)
        {
            float length = normal.Length();
            if (length == 0f || !float.IsFinite(length)) return Matrix4x4.Identity;
            var direction = normal / length;
            var perpendicular = Perpendicular(direction);
            var third = Vector3.Cross(direction, perpendicular);
            return orientZ ? Basis(third, -perpendicular, direction) : Basis(direction, perpendicular, third);
        }

        /// <summary>VRF MathUtils.Perpendicular.</summary>
        static Vector3 Perpendicular(Vector3 d)
        {
            var guess = PMath.SafeNormalize(new Vector3((1f - d.Z) * d.Y * d.Y + d.Z, 0f, -d.X), Vector3.Zero, 0f);
            return PMath.SafeNormalize(guess - d * Vector3.Dot(guess, d), Vector3.Zero, 0f);
        }

        static Matrix4x4 Basis(Vector3 x, Vector3 y, Vector3 z) => new Matrix4x4(
            x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
    }
}
