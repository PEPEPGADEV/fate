using System;
using System.Collections.Generic;
using System.Numerics;
using Fbt.Core;

namespace Fbt.Vfx
{
    internal interface IReusableState
    {
        void Reset();
    }

    /// <summary>Base of every .vpcf function (VRF ParticleFunction): end-cap phase, strength and its fade window.</summary>
    public abstract class Function
    {
        public readonly string ClassName;
        public virtual bool UsesControlPointModel => false;
        public virtual bool NeedsBonePose => false;
        public virtual ulong RequiredInitialFields => 0UL;
        internal virtual int ScaleControlPoint => -1;
        internal virtual bool WritesParentControlPoint => false;
        internal virtual bool WritesControlPointOrLifecycle => false;
        internal virtual bool ReadsParentParticles => false;
        internal int StateSlot = -1;
        protected void AllocateStateSlot() => StateSlot = ParticleSystemDefinition.AllocStateSlot();
        internal virtual void InitState(ParticleSystem s) { }
        protected static ulong Mask(Field f) => (uint)f < Fields.Count ? 1UL << (int)f : 0UL;
        enum EndCapMode : byte { AlwaysOn, EndCapOn, EndCapOff }
        readonly EndCapMode endCapMode;
        protected readonly float FadeInStart, FadeInEnd, FadeOutStart, FadeOutEnd, FadeOscillatePeriod;
        readonly FloatInput opStrength;
        readonly bool normalizeToStopTime;
        readonly float timeOffsetMin, timeOffsetMax, timeScaleMin, timeScaleMax;
        readonly int timeOffsetSeed, timeScaleSeed;
        readonly bool fadeCurveIsUnity;

        protected Function(Kv kv)
        {
            ClassName = kv.Str("_class");
            string endCapState = kv.Str("m_nOpEndCapState", "PARTICLE_ENDCAP_ALWAYS_ON");
            endCapMode = endCapState == "PARTICLE_ENDCAP_ALWAYS_ON" ? EndCapMode.AlwaysOn
                : endCapState == "PARTICLE_ENDCAP_ENDCAP_ON" ? EndCapMode.EndCapOn
                : EndCapMode.EndCapOff;
            FadeInStart = kv.Float("m_flOpStartFadeInTime");
            FadeInEnd = kv.Float("m_flOpEndFadeInTime");
            FadeOutStart = kv.Float("m_flOpStartFadeOutTime");
            FadeOutEnd = kv.Float("m_flOpEndFadeOutTime");
            FadeOscillatePeriod = kv.Float("m_flOpFadeOscillatePeriod");
            opStrength = kv.FloatInput("m_flOpStrength", 1f);
            normalizeToStopTime = kv.Bool("m_bNormalizeToStopTime");
            timeOffsetMin = kv.Float("m_flOpTimeOffsetMin");
            timeOffsetMax = kv.Float("m_flOpTimeOffsetMax");
            timeScaleMin = kv.Float("m_flOpTimeScaleMin", 1f);
            timeScaleMax = kv.Float("m_flOpTimeScaleMax", 1f);
            timeOffsetSeed = kv.Int("m_nOpTimeOffsetSeed");
            timeScaleSeed = kv.Int("m_nOpTimeScaleSeed");
            fadeCurveIsUnity = FadeInStart == 0f && FadeInEnd == 0f && FadeOutStart == 0f && FadeOutEnd == 0f
                && (timeOffsetSeed == 0 || (timeOffsetMin == 0f && timeOffsetMax == 0f))
                && (timeScaleSeed == 0 || (timeScaleMin == 1f && timeScaleMax == 1f));
        }

        public bool RunsInCurrentPhase(ParticleSystem s) =>
            endCapMode == EndCapMode.AlwaysOn || s.InEndCap == (endCapMode == EndCapMode.EndCapOn);

        /// <summary>A restart preserves live particles and calls only functions with restart state.</summary>
        public virtual void Restart(ParticleSystem s) { }

        /// <summary>
        /// How strongly the function applies this step (VRF GetOperatorRunStrength): m_flOpStrength
        /// times the fade in/out window over the function time, 0 outside its end-cap phase.
        /// </summary>
        public float Strength(ParticleSystem s)
        {
            if (!RunsInCurrentPhase(s)) return 0f;
            float strength = opStrength.Eval(s);
            if (fadeCurveIsUnity || strength <= 0f) return strength;
            return Math.Max(0f, strength) * FadeInOut(FunctionTime(s));
        }

        /// <summary>Past the end of the fade-out window (not for oscillating windows).</summary>
        protected bool IsPastFadeOut(ParticleSystem s) =>
            FadeOscillatePeriod == 0f && FadeOutEnd > 0f && FunctionTime(s) > FadeOutEnd;

        protected float FunctionTime(ParticleSystem s)
        {
            if (FadeOscillatePeriod > 0f) return 1f / FadeOscillatePeriod * s.Age % 1f;
            float time = Math.Max(0f, s.Age - s.OperatorTimeBase);
            if (normalizeToStopTime && endCapMode == EndCapMode.EndCapOn) time = Math.Max(0f, time - s.EndCapStart);
            if (timeOffsetSeed != 0)
                time = Math.Max(0f, time + s.Random.ForSampleBetween(s.Random.Seed + timeOffsetSeed, timeOffsetMin, timeOffsetMax));
            if (timeScaleSeed != 0 && time > FadeInStart)
            {
                float scale = 1f / Math.Max(0.0001f, s.Random.ForSampleBetween(s.Random.Seed + timeScaleSeed, timeScaleMin, timeScaleMax));
                time = FadeInStart + scale * (time - FadeInStart);
            }
            return time;
        }

        float FadeInOut(float time)
        {
            if (FadeInStart > time) return 0f;
            if (FadeOutEnd > 0f && FadeOutEnd < time) return 0f;
            float inEnd = Math.Max(FadeInEnd, FadeInStart);
            float outStart = Math.Max(FadeOutStart, inEnd);
            float outEnd = Math.Max(FadeOutEnd, outStart);
            float strength = 1f;
            if (inEnd > time && inEnd > FadeInStart) strength = Math.Min(strength, (time - FadeInStart) / (inEnd - FadeInStart));
            if (time > outStart && outEnd > outStart) strength = Math.Min(strength, (time - outEnd) / (outStart - outEnd));
            return strength;
        }
    }

    public abstract class PreEmissionOperator : Function
    {
        /// <summary>m_bRunOnce: runs on the first frame only.</summary>
        public readonly bool RunOnce;
        protected PreEmissionOperator(Kv kv) : base(kv) { RunOnce = kv.Bool("m_bRunOnce"); }
        public abstract void Operate(ParticleSystem s, float strength);
    }

    public abstract class Emitter : Function
    {
        /// <summary>Position among the created emitters (VRF EmitterIndex), for m_nAssociatedEmitterIndex.</summary>
        public int Index { get; internal set; }
        protected Emitter(Kv kv) : base(kv) { }
        /// <summary>True when it listens for parent particle deaths instead of emitting on the clock.</summary>
        public virtual bool EmitsOnParentKill => false;
        /// <summary>Adds particles through <see cref="ParticleSystem.AddParticle"/> with their creation times.</summary>
        public abstract void Emit(ParticleSystem s, float strength);
        public abstract bool MayCreateMoreParticles(ParticleSystem s);
        public virtual void StopEmission(ParticleSystem s) { }
        /// <summary>
        /// VRF SkipToTime for m_flPreSimulationTime: the time to resimulate from to reach
        /// <paramref name="time"/>; <paramref name="time"/> itself when nothing needs replaying.
        /// </summary>
        public virtual float ResimulateFrom(ParticleSystem s, float time) => time;
    }

    public abstract class Initializer : Function
    {
        /// <summary>m_nAssociatedEmitterIndex: runs only for particles of that emitter; -1 for all.</summary>
        public readonly int AssociatedEmitterIndex;
        /// <summary>Position in m_Initializers counting disabled entries (VRF DefinitionIndex).</summary>
        public int DefinitionIndex { get; internal set; } = -1;
        protected Initializer(Kv kv) : base(kv) { AssociatedEmitterIndex = kv.Int("m_nAssociatedEmitterIndex", -1); }
        /// <summary>The attributes it declares it writes (VRF WrittenFields), for the behavior-version-below-6 rule.</summary>
        public abstract ulong WrittenFields { get; }
        /// <summary>Initializes particles [first, Count).</summary>
        public abstract void Initialize(ParticleSystem s, int first);
    }

    public abstract class Operator : Function
    {
        protected Operator(Kv kv) : base(kv) { }
        /// <param name="strength">From <see cref="Function.Strength"/>, above 0.</param>
        public abstract void Operate(ParticleSystem s, float strength);

        protected static float BlendByStrength(float current, float value, float strength) =>
            strength >= 1f ? value : value * strength + current * (1f - strength);

        protected static Vector3 BlendByStrength(Vector3 current, Vector3 value, float strength) =>
            strength >= 1f ? value : value * strength + current * (1f - strength);
    }

    /// <summary>m_ForceGenerators entry: adds acceleration that C_OP_BasicMovement integrates.</summary>
    public abstract class ForceGenerator : Function
    {
        protected ForceGenerator(Kv kv) : base(kv) { }
        [ThreadStatic] static Vector3 currentMovementGravity;
        /// <summary>The gravity BasicMovement uses this step (thread-local so Parallel.For never races on shared definitions).</summary>
        public Vector3 MovementGravity
        {
            get => currentMovementGravity;
            internal set => currentMovementGravity = value;
        }
        public abstract void AddForces(ParticleSystem s, Vector3[] forces, float strength);
    }

    /// <summary>m_Constraints entry: run by C_OP_BasicMovement after integration.</summary>
    public abstract class Constraint : Function
    {
        protected Constraint(Kv kv) : base(kv) { }
        public virtual bool IsFinal => false;
        /// <summary>Returns true when it moved a particle (the other constraints then run again).</summary>
        public abstract bool Apply(ParticleSystem s, float strength);
    }

    /// <summary>Renderer settings; the view reads them to draw.</summary>
    public abstract class Renderer : Function
    {
        protected Renderer(Kv kv) : base(kv) { }
        /// <summary>Per-step simulation hook run after operators (e.g. RenderRopes updating RopeSegmentData).</summary>
        public virtual void Simulate(ParticleSystem s) { }
    }

    public sealed class ChildRef
    {
        public string Path;
        public ParticleSystemDefinition Definition;
        public float Delay;
        public bool EndCap, Disabled;
    }

    /// <summary>A parsed .vpcf (VRF ParticleSystemSimulation setup): system settings, constants, functions, children.</summary>
    public sealed class ParticleSystemDefinition
    {
        /// <summary>VRF ParticleCollection.MAX_PARTICLES.</summary>
        public const int ParticleCeiling = 20000;

        public readonly string Path;
        public readonly int FormatVersion, BehaviorVersion, FirstMultipleOverride, InitialParticles, MaxParticles;
        public readonly float MinimumTimeStep, MaximumTimeStep, MinimumSimTime, MaximumSimTime, PreSimulationTime, StopSimulationAfterTime;
        public readonly int MinimumFrames;
        public readonly List<PreEmissionOperator> PreEmissionOperators = new List<PreEmissionOperator>();
        public readonly List<Emitter> Emitters = new List<Emitter>();
        public readonly List<Initializer> Initializers = new List<Initializer>();
        public readonly List<Operator> Operators = new List<Operator>();
        public readonly List<ForceGenerator> ForceGenerators = new List<ForceGenerator>();
        public readonly List<Constraint> Constraints = new List<Constraint>();
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public readonly List<ChildRef> Children = new List<ChildRef>();
        /// <summary>Classes this file uses that have no implementation: skipped when it plays.</summary>
        public readonly List<string> Unsupported = new List<string>();
        /// <summary>The parsed file, for the importer's field audit (<see cref="KvAudit"/>).</summary>
        public readonly Dictionary<string, object> Source;
        public readonly bool HitboxesFallBackToRenderBounds;
        public static readonly string[] FunctionLists =
            { "m_PreEmissionOperators", "m_Emitters", "m_Initializers", "m_Operators", "m_ForceGenerators", "m_Constraints", "m_Renderers" };

        // VRF ParticleSystemSimulation.ClassVersionRanges: outside its range a function is dropped.
        static readonly (string cls, int min, int max)[] classVersionRanges =
        {
            ("C_INIT_CreateSequentialPath", int.MinValue, 7), ("C_INIT_CreateSequentialPathV2", 8, int.MaxValue),
            ("C_OP_InheritFromParentParticles", int.MinValue, 8), ("C_OP_InheritFromParentParticlesV2", 9, int.MaxValue),
            ("C_OP_LockToSavedSequentialPath", int.MinValue, 7), ("C_OP_LockToSavedSequentialPathV2", 8, int.MaxValue),
        };

        readonly float[] constantFloats = new float[Fields.Count];
        readonly Vector3[] constantVectors = new Vector3[Fields.Count];

        [ThreadStatic] static ulong parseReferencedFieldsMask, parseInputInitialFieldsMask;
        [ThreadStatic] static int parseStateSlotCount;
        [ThreadStatic] static bool parseCollecting;

        internal static void RecordField(Field f)
        {
            if (parseCollecting && (uint)f < Fields.Count)
                parseReferencedFieldsMask |= 1UL << (int)f;
        }

        internal static void RecordInitialField(Field f)
        {
            if (parseCollecting && (uint)f < Fields.Count)
                parseInputInitialFieldsMask |= 1UL << (int)f;
        }

        internal static int AllocStateSlot() => parseCollecting ? parseStateSlotCount++ : -1;

        /// <param name="loadChild">Resolves a child path ("particles/x.vpcf") to its definition, or null.</param>
        public ParticleSystemDefinition(string path, string text, Func<string, ParticleSystemDefinition> loadChild)
        {
            Path = path;
            FormatVersion = ParseFormatVersion(text);
            var parsed = Kv3.Parse(text);
            Source = KvAudit.Enabled ? parsed : null;
            var kv = new Kv(parsed);
            HitboxesFallBackToRenderBounds = kv.Bool("m_bShouldHitboxesFallbackToRenderBounds", true);
            BehaviorVersion = kv.Int("m_nBehaviorVersion");
            FirstMultipleOverride = kv.Int("m_nFirstMultipleOverride_BackwardCompat", -1);
            InitialParticles = Math.Max(0, kv.Int("m_nInitialParticles"));
            MaxParticles = Math.Clamp(kv.Int("m_nMaxParticles", 1000), 1, ParticleCeiling);
            MinimumTimeStep = kv.Float("m_flMinimumTimeStep");
            float maxStep = kv.Float("m_flMaximumTimeStep", 0.1f);
            MaximumTimeStep = maxStep > 0f ? maxStep : 0.1f;
            MinimumSimTime = kv.Float("m_flMinimumSimTime");
            MaximumSimTime = kv.Float("m_flMaximumSimTime");
            MinimumFrames = kv.Int("m_nMinimumFrames");
            PreSimulationTime = kv.Float("m_flPreSimulationTime");
            StopSimulationAfterTime = kv.Float("m_flStopSimulationAfterTime", 1e9f);
            GroupId = kv.Int("m_nGroupID");

            ulong prevRef = parseReferencedFieldsMask, prevInit = parseInputInitialFieldsMask;
            int prevSlots = parseStateSlotCount;
            bool prevCollecting = parseCollecting;
            parseReferencedFieldsMask = 0UL;
            parseInputInitialFieldsMask = 0UL;
            parseStateSlotCount = 0;
            parseCollecting = true;
            ulong referencedFieldsMask = 0UL, inputInitialFieldsMask = 0UL;
            int rawRenderers = 0, disabledRenderers = 0;
            try
            {
                ReadConstants(kv);
                IgnoreSystemFields(kv);
                ReadDrawFields(kv);

                Read(kv, "m_PreEmissionOperators", PreEmissionOperators);
                Read(kv, "m_Emitters", Emitters);
                FirstMultipleOverride = ReadInitializers(kv, FirstMultipleOverride);
                Read(kv, "m_Operators", Operators);
                Read(kv, "m_ForceGenerators", ForceGenerators);
                Read(kv, "m_Constraints", Constraints);
                Read(kv, "m_Renderers", Renderers, out rawRenderers, out disabledRenderers);
                referencedFieldsMask = parseReferencedFieldsMask;
                inputInitialFieldsMask = parseInputInitialFieldsMask;
                StateSlotCount = parseStateSlotCount;
            }
            finally
            {
                parseReferencedFieldsMask = prevRef;
                parseInputInitialFieldsMask = prevInit;
                parseStateSlotCount = prevSlots;
                parseCollecting = prevCollecting;
            }
            foreach (var r in Renderers) if (r is FunctionRenderer fr) fr.SystemSorts = ShouldSort;

            foreach (var o in kv.List("m_Children"))
            {
                var c = new Kv(o as Dictionary<string, object>);
                var child = new ChildRef
                {
                    Path = c.Str("m_ChildRef"),
                    Delay = c.Float("m_flDelay"),
                    EndCap = c.Bool("m_bEndCap"),
                    Disabled = c.Bool("m_bDisableChild"),
                };
                if (child.Path != null && !child.Disabled) child.Definition = loadChild?.Invoke(child.Path);
                Children.Add(child);
            }

            ulong scaleCpMask = 0UL, initialFieldsMask = inputInitialFieldsMask;
            bool usesCpModel = false, needsBonePoseOnEmit = false, needsBonePosePerStep = false;
            bool localWritesParentCp = false, writesCpOrLifecycle = false, readsParentParticles = false;
            ScanFunctions(PreEmissionOperators, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePosePerStep, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);
            ScanFunctions(Emitters, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePoseOnEmit, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);
            ScanFunctions(Initializers, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePoseOnEmit, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);
            ScanFunctions(Operators, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePosePerStep, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);
            ScanFunctions(ForceGenerators, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePosePerStep, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);
            ScanFunctions(Constraints, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePosePerStep, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);
            ScanFunctions(Renderers, ref scaleCpMask, ref initialFieldsMask, ref usesCpModel, ref needsBonePosePerStep, ref localWritesParentCp, ref writesCpOrLifecycle, ref readsParentParticles);

            bool emitsOnParentKill = false, hasContinuousEmitter = false;
            for (int i = 0; i < Emitters.Count; i++)
            {
                if (Emitters[i].EmitsOnParentKill) emitsOnParentKill = true;
                if (Emitters[i] is ContinuousEmitter) hasContinuousEmitter = true;
            }
            EmitsOnParentKill = emitsOnParentKill;
            ScaleControlPoints = BuildControlPointList(scaleCpMask);
            ReadsRopeSegmentData = (referencedFieldsMask & (1UL << (int)Field.RopeSegmentData)) != 0;
            InitialFieldsMask = initialFieldsMask;
            LocalNeedsBonePoseOnEmit = needsBonePoseOnEmit;
            ReadsParentParticles = readsParentParticles;

            bool needsBonePose = needsBonePoseOnEmit || needsBonePosePerStep;
            bool needsMainThread = false, hasModelRenderer = false, hasSoundRenderer = false, hasLightRenderer = false, hasProjectedRenderer = false, depth = false, color = false, hasKillChildren = false;
            bool childSubtreeWritesParentCp = false, anyChildReadsParentParticles = false, treeHasRestartOrAutoEndCap = false;
            int enabledChildCount = 0, nonEndCapChildCount = 0, endCapChildCount = 0;
            int treeNodes = 1;
            for (int i = 0; i < PreEmissionOperators.Count; i++)
                if (PreEmissionOperators[i] is StopAfterCPDuration || PreEmissionOperators[i] is PlayEndCapWhenFinished)
                { treeHasRestartOrAutoEndCap = true; break; }
            for (int i = 0; i < Operators.Count; i++)
            {
                if (Operators[i] is SetControlPointsToModelParticles m && m.FollowAttachment && !string.IsNullOrEmpty(m.Attachment))
                    needsMainThread = true;
                else if (Operators[i] is RestartAfterDuration)
                    treeHasRestartOrAutoEndCap = true;
            }
            for (int i = 0; i < Renderers.Count; i++)
            {
                var r = Renderers[i];
                if (r is RenderModels) hasModelRenderer = true;
                else if (r is RenderSound) hasSoundRenderer = true;
                else if (r is RenderDeferredLight) hasLightRenderer = true;
                else if (r is RenderProjected) { hasProjectedRenderer = true; depth = true; }
                else if (r is SpriteCard sc) { depth |= sc.WantsSceneDepth; color |= sc.WantsSceneColor; }
            }
            for (int i = 0; i < Children.Count; i++)
            {
                var c = Children[i];
                if (c.Disabled || c.Definition == null) continue;
                var d = c.Definition;
                enabledChildCount++;
                if (c.EndCap) endCapChildCount++;
                else nonEndCapChildCount++;
                treeNodes += d.TreeNodeCount;
                needsMainThread |= d.NeedsMainThreadStep;
                hasModelRenderer |= d.HasModelRenderer;
                hasSoundRenderer |= d.HasSoundRenderer;
                hasLightRenderer |= d.HasLightRenderer;
                hasProjectedRenderer |= d.HasProjectedRenderer;
                usesCpModel |= d.UsesControlPointModel;
                needsBonePose |= d.NeedsBonePose;
                needsBonePosePerStep |= d.NeedsBonePosePerStep;
                treeHasRestartOrAutoEndCap |= d.TreeHasRestartOrAutoEndCap;
                depth |= d.TreeWantsSceneDepth;
                color |= d.TreeWantsSceneColor;
                hasKillChildren |= d.EmitsOnParentKill;
                childSubtreeWritesParentCp |= d.SubtreeWritesParentControlPoint;
                anyChildReadsParentParticles |= d.ReadsParentParticles;
            }
            TreeNodeCount = treeNodes;
            NeedsMainThreadStep = needsMainThread;
            HasModelRenderer = hasModelRenderer;
            HasSoundRenderer = hasSoundRenderer;
            HasLightRenderer = hasLightRenderer;
            HasProjectedRenderer = hasProjectedRenderer;
            UsesControlPointModel = usesCpModel;
            NeedsBonePose = needsBonePose;
            NeedsBonePosePerStep = needsBonePosePerStep;
            TreeHasRestartOrAutoEndCap = treeHasRestartOrAutoEndCap;
            TreeWantsSceneDepth = depth;
            TreeWantsSceneColor = color;
            HasKillListeningChildren = hasKillChildren;
            SubtreeWritesParentControlPoint = localWritesParentCp || childSubtreeWritesParentCp;
            CanStepChildrenInParallel = enabledChildCount >= 2 && !childSubtreeWritesParentCp && !needsMainThread;
            bool allRenderersDisabled = rawRenderers > 0 && disabledRenderers == rawRenderers && Renderers.Count == 0;
            SkipEmission = allRenderersDisabled
                && hasContinuousEmitter
                && nonEndCapChildCount > 0
                && endCapChildCount == 0
                && Unsupported.Count == 0
                && !writesCpOrLifecycle
                && !hasKillChildren
                && !anyChildReadsParentParticles;
        }

        /// <summary>True when stepping this tree must run on the main thread (model attachment CP bindings).</summary>
        public readonly bool NeedsMainThreadStep;
        /// <summary>True when any enabled node in this tree has a C_OP_RenderModels renderer.</summary>
        public readonly bool HasModelRenderer;
        /// <summary>True when any enabled node in this tree has a C_OP_RenderSound renderer.</summary>
        public readonly bool HasSoundRenderer;
        /// <summary>True when any enabled node in this tree has a C_OP_RenderDeferredLight renderer.</summary>
        public readonly bool HasLightRenderer;
        /// <summary>True when any enabled node in this tree has a C_OP_RenderProjected renderer.</summary>
        public readonly bool HasProjectedRenderer;
        /// <summary>True when any function in this tree reads a control point's bound model or live model object.</summary>
        public readonly bool UsesControlPointModel;
        /// <summary>True when any function in this tree reads live bone poses.</summary>
        public readonly bool NeedsBonePose;
        /// <summary>True when any operator, force generator, constraint, pre-emission operator, or renderer in this tree reads live bone poses per step.</summary>
        public readonly bool NeedsBonePosePerStep;
        /// <summary>True when any operator in this tree may restart emission or trigger EndCap mid-step.</summary>
        internal readonly bool TreeHasRestartOrAutoEndCap;
        /// <summary>True when this node has 2+ enabled children and no enabled child subtree writes a parent/root control point.</summary>
        public readonly bool CanStepChildrenInParallel;
        /// <summary>Total enabled nodes in this definition tree including self.</summary>
        public readonly int TreeNodeCount;
        /// <summary>True when any spritecard renderer in this tree uses scene depth feathering.</summary>
        public readonly bool TreeWantsSceneDepth;
        /// <summary>True when any spritecard renderer in this tree refracts the scene opaque texture.</summary>
        public readonly bool TreeWantsSceneColor;
        internal readonly int[] ScaleControlPoints;
        internal readonly int StateSlotCount;
        internal readonly bool LocalNeedsBonePoseOnEmit;
        internal readonly bool SubtreeWritesParentControlPoint;
        internal readonly bool ReadsParentParticles;
        internal readonly bool SkipEmission;
        internal readonly bool EmitsOnParentKill;
        internal readonly bool HasKillListeningChildren;
        internal readonly bool ReadsRopeSegmentData;
        internal readonly ulong InitialFieldsMask;

        static void ScanFunctions<T>(
            List<T> list,
            ref ulong scaleCpMask,
            ref ulong initialMask,
            ref bool usesCpModel,
            ref bool needsBonePose,
            ref bool writesParentCp,
            ref bool writesCpOrLifecycle,
            ref bool readsParentParticles) where T : Function
        {
            for (int i = 0; i < list.Count; i++)
            {
                var fn = list[i];
                usesCpModel |= fn.UsesControlPointModel;
                needsBonePose |= fn.NeedsBonePose;
                writesParentCp |= fn.WritesParentControlPoint;
                writesCpOrLifecycle |= fn.WritesControlPointOrLifecycle;
                readsParentParticles |= fn.ReadsParentParticles;
                initialMask |= fn.RequiredInitialFields;
                int cp = fn.ScaleControlPoint;
                if ((uint)cp < ParticleSystem.MaxControlPoints) scaleCpMask |= 1UL << cp;
            }
        }

        static int[] BuildControlPointList(ulong mask)
        {
            if (mask == 0UL) return Array.Empty<int>();
            int count = 0;
            for (ulong m = mask; m != 0; m &= m - 1) count++;
            var cps = new int[count];
            int idx = 0;
            for (int cp = 0; cp < ParticleSystem.MaxControlPoints; cp++)
                if ((mask & (1UL << cp)) != 0) cps[idx++] = cp;
            return cps;
        }

        /// <summary>Pre-resolves sprite sheets on every renderer layer in this tree so parallel fills never load assets.</summary>
        public void ResolveSheets(Func<string, SpriteSheet> sheetOf)
        {
            if (sheetOf == null) return;
            foreach (var r in Renderers)
                if (r is SpriteCard card)
                    for (int l = 0; l < card.Layers.Length; l++) card.Layers[l].ResolveSheet(sheetOf);
            foreach (var c in Children)
                if (!c.Disabled && c.Definition != null) c.Definition.ResolveSheets(sheetOf);
        }

        /// <summary>VRF ParticleBuffer.CreateConstants.</summary>
        void ReadConstants(Kv kv)
        {
            constantFloats[(int)Field.LifeDuration] = 1f;
            constantFloats[(int)Field.Alpha] = 1f;
            constantFloats[(int)Field.AlphaAlternate] = 1f;
            constantVectors[(int)Field.Color] = Vector3.One;
            constantFloats[(int)Field.Radius] = 5f;
            constantFloats[(int)Field.TrailLength] = 0.1f;
            constantFloats[(int)Field.ForceScale] = 1f;
            constantFloats[(int)Field.ParentParticleIndex] = -1f;
            constantFloats[(int)Field.ParentParticleId] = int.MinValue;
            constantVectors[(int)Field.GlowRgb] = Vector3.One;
            constantFloats[(int)Field.GlowAlpha] = 1f;
            constantFloats[(int)Field.ShaderExtraData1] = 1f;
            constantFloats[(int)Field.ShaderExtraData2] = 1f;

            var rgba = kv.List("m_ConstantColor");
            if (rgba.Count >= 3)
            {
                constantVectors[(int)Field.Color] = new Vector3(N(rgba[0]), N(rgba[1]), N(rgba[2])) / 255f;
                if (rgba.Count > 3) constantFloats[(int)Field.Alpha] = N(rgba[3]) / 255f;
            }
            constantFloats[(int)Field.Radius] = kv.Float("m_flConstantRadius", 5f);
            constantFloats[(int)Field.LifeDuration] = kv.Float("m_flConstantLifespan", 1f);
            // VRF: unlike every other source of these attributes, the constants are not converted from degrees.
            constantFloats[(int)Field.Roll] = kv.Float("m_flConstantRotation");
            constantFloats[(int)Field.RollSpeed] = kv.Float("m_flConstantRotationSpeed");
            constantVectors[(int)Field.Normal] = kv.Vec("m_ConstantNormal", Vector3.UnitZ);
            constantFloats[(int)Field.SequenceNumber] = kv.Int("m_nConstantSequenceNumber");
            constantFloats[(int)Field.SecondSequenceNumber] = kv.Int("m_nConstantSequenceNumber1");
        }

        /// <summary>System fields that do not change what a playing effect simulates or draws here.</summary>
        static void IgnoreSystemFields(Kv kv)
        {
            kv.Ignore("m_controlPointConfigurations", "editor preview setups of the control points");
            kv.Ignore("m_BoundingBoxMin", "visibility bounds padding; the view draws without culling");
            kv.Ignore("m_BoundingBoxMax", "visibility bounds padding; the view draws without culling");
            kv.Ignore("m_flCullRadius", "engine culling");
            kv.Ignore("m_nCullControlPoint", "engine culling");
            kv.Ignore("m_flNoDrawTimeToGoToSleep", "engine sleep of undrawn systems");
            kv.Ignore("m_hLowViolenceDef", "low-violence replacement effect");
            kv.Ignore("m_bEnableNamedValues", "named values are set by the engine API, never by this game");
            kv.Ignore("m_nViewModelEffect", "first-person view model flag");
        }

        /// <summary>m_nGroupID: the group this system belongs to among its parent's children (child-group operators).</summary>
        public int GroupId { get; private set; }

        /// <summary>m_bShouldSort: false draws the particles unsorted (VRF does not read it; Source 2 does).</summary>
        public bool ShouldSort { get; private set; } = true;
        /// <summary>Squared camera distances (Source units) where the effect starts fading and stops drawing; float.MaxValue for none. Read from the root.</summary>
        public float MaxDrawDistanceSquared { get; private set; }
        public float StartFadeDistanceSquared { get; private set; }
        /// <summary>m_bScreenSpaceEffect: laid out in a fixed view and drawn over the screen.</summary>
        public bool IsScreenSpaceEffect { get; private set; }
        /// <summary>Units added to the camera distance the effect is sorted by among others.</summary>
        public float DepthSortBias { get; private set; }
        /// <summary>The control point the effect is sorted by, or -1 for its bounds' centre.</summary>
        public int SortOverridePositionControlPoint { get; private set; } = -1;
        public bool InfiniteBounds { get; private set; }

        /// <summary>VRF ParticleSystemSimulation's draw settings.</summary>
        void ReadDrawFields(Kv kv)
        {
            ShouldSort = kv.Bool("m_bShouldSort", true);
            float maxDraw = kv.Float("m_flMaxDrawDistance", -1f);
            float startFade = kv.Float("m_flStartFadeDistance", 200000f);
            if (maxDraw == -1f) maxDraw = 1e6f;
            static float Sq(float d) => d < 1e10f ? d * d : float.MaxValue;
            if (maxDraw > 0f)
            {
                if (startFade < 0f) startFade = Math.Max(0f, maxDraw + startFade);
                MaxDrawDistanceSquared = Sq(maxDraw);
                StartFadeDistanceSquared = Sq(startFade);
            }
            else MaxDrawDistanceSquared = StartFadeDistanceSquared = float.MaxValue;
            IsScreenSpaceEffect = kv.Bool("m_bScreenSpaceEffect");
            DepthSortBias = kv.Float("m_flDepthSortBias");
            SortOverridePositionControlPoint = kv.Int("m_nSortOverridePositionCP", -1);
            InfiniteBounds = kv.Bool("m_bInfiniteBounds");
            kv.Ignore("m_hSnapshot", "skinned snapshot functions read vertices from the model bound to m_nSnapshotControlPointNumber");
            kv.Ignore("m_nSnapshotControlPoint", "skinned snapshot functions read vertices from the model bound to m_nSnapshotControlPointNumber");
        }

        static float N(object o) => o is double d ? (float)d : 0f;

        // VRF Vpcf7ToVpcf8: pre-vpcf8 (including format:generic) definitions list creation and override
        // initializers in arbitrary order; stable-partition multiple-override initializers to the tail
        // so creation initializers (e.g. C_INIT_CreateWithinSphere) always write Position/PositionPrevious
        // before velocity/offset initializers (e.g. C_INIT_InitialVelocityNoise) adjust them.
        static readonly HashSet<string> LegacyMultipleOverrideInitializers = new HashSet<string>(StringComparer.Ordinal)
        {
            "C_INIT_CreateOnModelAtHeight", "C_INIT_SetHitboxToClosest", "C_INIT_PositionOffset",
            "C_INIT_PositionOffsetToCP", "C_INIT_PositionPlaceOnGround", "C_INIT_VelocityFromNormal",
            "C_INIT_VelocityRandom", "C_INIT_InitialVelocityNoise", "C_INIT_InitialVelocityFromHitbox",
            "C_INIT_VelocityRadialRandom", "C_INIT_RandomVectorComponent", "C_INIT_AddVectorToVector",
            "C_INIT_SequenceFromCP", "C_INIT_PositionWarp", "C_INIT_RemapScalar",
            "C_INIT_RemapParticleCountToScalar", "C_INIT_InheritVelocity", "C_INIT_VelocityFromCP",
            "C_INIT_AgeNoise", "C_INIT_SequenceLifeTime", "C_INIT_RemapScalarToVector",
            "C_INIT_OffsetVectorToVector", "C_INIT_InitialRepulsionVelocity", "C_INIT_RandomYawFlip",
            "C_INIT_RemapCPtoScalar", "C_INIT_RemapCPtoVector", "C_INIT_RemapTransformtoVector",
            "C_INIT_InheritFromParentParticles", "C_INIT_DistanceToCPInit", "C_INIT_LifespanFromVelocity",
            "C_INIT_ModelCull", "C_INIT_RtEnvCull", "C_INIT_NormalOffset", "C_INIT_RemapSpeedToScalar",
            "C_OP_InitSetSnapshotOnCP", "C_INIT_SetRigidAttachment", "C_INIT_RemapInitialVisibilityScalar",
            "C_INIT_GlobalScale", "C_INIT_MakeShapes", "C_INIT_RemapNamedModelElementToScalar",
        };

        static bool IsLegacyMultipleOverride(object raw)
        {
            if (!(raw is Dictionary<string, object> d) || !(d.TryGetValue("_class", out var c) && c is string cls))
                return false;
            return cls switch
            {
                "C_INIT_CreateInEpitrochoid" => d.TryGetValue("m_bOffsetExistingPos", out var b) && b is true,
                "C_INIT_MoveBetweenPoints" => d.TryGetValue("m_bTrailBias", out var b) && b is true,
                "C_INIT_InitFromCPSnapshot" => d.TryGetValue("m_nAttributeToWrite", out var n) && n is double v && (int)v == 2,
                _ => LegacyMultipleOverrideInitializers.Contains(cls),
            };
        }

        int ReadInitializers(Kv kv, int firstMultipleOverride)
        {
            var rawList = kv.List("m_Initializers");
            if (FormatVersion < 8 && firstMultipleOverride < 0 && rawList.Count > 1)
            {
                List<object> nonMatching = null, matching = null;
                for (int i = 0; i < rawList.Count; i++)
                {
                    if (IsLegacyMultipleOverride(rawList[i]))
                    {
                        matching ??= new List<object>();
                        matching.Add(rawList[i]);
                    }
                    else
                    {
                        nonMatching ??= new List<object>();
                        nonMatching.Add(rawList[i]);
                    }
                }
                if (matching != null && nonMatching != null)
                {
                    var reordered = new List<object>(rawList.Count);
                    reordered.AddRange(nonMatching);
                    reordered.AddRange(matching);
                    ReadList(reordered, Initializers, out _, out _);
                    return nonMatching.Count;
                }
            }
            ReadList(rawList, Initializers, out _, out _);
            return firstMultipleOverride;
        }

        /// <summary>VRF SetupFunctions: disabled and out-of-version entries are dropped but keep their definition index.</summary>
        void Read<T>(Kv kv, string key, List<T> into) where T : Function => ReadList(kv.List(key), into, out _, out _);

        void Read<T>(Kv kv, string key, List<T> into, out int rawCount, out int disabledCount) where T : Function =>
            ReadList(kv.List(key), into, out rawCount, out disabledCount);

        void ReadList<T>(List<object> list, List<T> into, out int rawCount, out int disabledCount) where T : Function
        {
            rawCount = 0;
            disabledCount = 0;
            int definitionIndex = 0, listIndex = 0;
            foreach (var o in list)
            {
                rawCount++;
                var f = new Kv(o as Dictionary<string, object>);
                string cls = f.Str("_class");
                bool disabled = f.Bool("m_bDisableOperator");
                if (disabled) disabledCount++;
                if (disabled || !InVersionRange(cls))
                {
                    if (disabled && BehaviorVersion < 5) listIndex++;
                    definitionIndex++;
                    continue;
                }
                if (Functions.Create(cls, f, BehaviorVersion) is T fn)
                {
                    if (fn is Initializer init) init.DefinitionIndex = definitionIndex;
                    else if (fn is Emitter emitter) emitter.Index = listIndex;
                    into.Add(fn);
                    listIndex++;
                }
                else Unsupported.Add(cls);
                definitionIndex++;
            }
        }

        bool InVersionRange(string cls)
        {
            foreach (var (name, min, max) in classVersionRanges)
                if (name == cls) return BehaviorVersion >= min && BehaviorVersion <= max;
            return true;
        }

        /// <summary>Binds every model renderer's list to loaded models across the tree; paths <paramref name="load"/> returns null for are never drawn.</summary>
        public void ResolveModels(Func<string, IParticleModel> load)
        {
            foreach (var r in Renderers) if (r is RenderModels models) models.Resolve(load);
            foreach (var c in Children) if (!c.Disabled && c.Definition != null) c.Definition.ResolveModels(load);
        }

        static int ParseFormatVersion(string text)
        {
            if (string.IsNullOrEmpty(text)) return 66;
            int idx = text.IndexOf("format:vpcf", StringComparison.Ordinal);
            if (idx < 0)
                return text.IndexOf("format:generic", StringComparison.Ordinal) >= 0 ? 0 : 66;
            idx += "format:vpcf".Length;
            int v = 0;
            while (idx < text.Length && text[idx] >= '0' && text[idx] <= '9') { v = v * 10 + (text[idx] - '0'); idx++; }
            return v > 0 ? v : 66;
        }

        public void ApplyConstants(ParticleBuffer b)
        {
            Array.Copy(constantFloats, b.ConstantFloats, Fields.Count);
            Array.Copy(constantVectors, b.ConstantVectors, Fields.Count);
        }
    }
}
