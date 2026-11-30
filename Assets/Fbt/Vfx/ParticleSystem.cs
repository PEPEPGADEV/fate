using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>Position and orientation an effect is bound to. Source axes: X forward, Y left, Z up.</summary>
    public struct ControlPoint
    {
        public Vector3 Position;
        public Vector3 Forward, Left, Up;
        /// <summary>The model bound to the point (VRF ControlPoint.ModelObject: the entity's model), or null.</summary>
        public IParticleModel Model;
        /// <summary>The live object showing <see cref="Model"/> there (VRF ControlPoint.ModelObject), or null when only a model is bound.</summary>
        public IParticleModelObject ModelObject;

        /// <summary>
        /// VRF ResolveModelObject()?.Transform.MaxAxisScale() ?? 1: the object's scale, else the point's
        /// own axes when it carries a model (VRF's stand-in object sits on the point), else 1.
        /// </summary>
        public float ModelObjectScale => ModelObject != null ? ModelObject.Scale
            : Model != null ? MathF.Max(Forward.Length(), MathF.Max(Left.Length(), Up.Length())) : 1f;

        public static ControlPoint At(Vector3 position) =>
            new ControlPoint { Position = position, Forward = Vector3.UnitX, Left = Vector3.UnitY, Up = Vector3.UnitZ };

        /// <summary>Local (x forward, y left, z up) to world.</summary>
        public Matrix4x4 Transform => new Matrix4x4(
            Forward.X, Forward.Y, Forward.Z, 0f,
            Left.X, Left.Y, Left.Z, 0f,
            Up.X, Up.Y, Up.Z, 0f,
            Position.X, Position.Y, Position.Z, 1f);

        public Matrix4x4 Rotation => new Matrix4x4(
            Forward.X, Forward.Y, Forward.Z, 0f,
            Left.X, Left.Y, Left.Z, 0f,
            Up.X, Up.Y, Up.Z, 0f,
            0f, 0f, 0f, 1f);
    }

    /// <summary>
    /// Random draws of one system instance, addressed as VRF ParticleRandom addresses its table:
    /// sequential draws, per-particle draws at seed + operator offset + field offset + particle id,
    /// and per-sample draws. The values come from a hash instead of Valve's table (view-only).
    /// </summary>
    public sealed class ParticleRandom
    {
        const int OperatorStride = 17;
        public int Seed { get; private set; }
        public int OperatorOffset { get; private set; }
        int queryCount;

        public ParticleRandom(int seed) { Seed = seed & 0xFFF; }

        public void Reset(int seed)
        {
            Seed = seed & 0xFFF;
            OperatorOffset = 0;
            queryCount = 0;
        }

        public void ResetOperatorOffset() => OperatorOffset = 0;
        public void AdvanceOperatorOffset() => OperatorOffset += OperatorStride;

        public float Next01() => At(queryCount++ + Seed);
        /// <summary>VRF PositionWarp displaces the random-table slot by the seed twice.</summary>
        public float NextSeededTwice() => At(queryCount++ + Seed + Seed);
        public float Between(float a, float b) => a + (b - a) * Next01();
        public int NextIndex(int count) => (int)(count * Next01());
        /// <summary>VRF NextOrSeeded: a non-zero authored seed draws from the caller's own counter, leaving the shared sequence alone.</summary>
        public float NextOrSeeded(int seed, ref int counter) => seed != 0 ? At(Seed + seed + counter++) : Next01();

        /// <summary>Same value for the same particle, operator slot and field every time it is read.</summary>
        public float ForParticle(int particleId, int fieldOffset = 0) => At(Seed + OperatorOffset + fieldOffset + particleId);
        public float ForParticleBetween(int particleId, int fieldOffset, float min, float max) =>
            min + (max - min) * ForParticle(particleId, fieldOffset);

        public static float ForSample(int sampleId) => At(sampleId);
        public float ForSampleBetween(int sampleId, float min, float max) => min + (max - min) * At(sampleId);

        /// <summary>VRF NextInUnitBall: uniform in the ball.</summary>
        public Vector3 InUnitBall(out float radiusFraction)
        {
            float interior = Next01() * 0.9999f + 0.0001f;
            float cosPolar = interior + interior - 1f;
            float azimuth = (Next01() * 0.9999f + 0.0001f) * 2f * MathF.PI;
            radiusFraction = MathF.Pow(Next01() * 0.9999f + 0.0001f, 1f / 3f);
            float sinPolar = MathF.Sqrt(Math.Max(0f, 1f - cosPolar * cosPolar));
            float ring = sinPolar * radiusFraction;
            return new Vector3(ring * MathF.Cos(azimuth), ring * MathF.Sin(azimuth), radiusFraction * cosPolar);
        }

        static float At(int index)
        {
            uint h = (uint)index;
            h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }

    /// <summary>
    /// One playing effect, simulated as VRF ParticleSystemSimulation simulates it: substeps, first
    /// frame, emitters with creation times, initializers under the behavior-version write rule,
    /// operators with kills applied after each, kill events to children, end cap and children
    /// with start delays. A renderer in the view draws <see cref="Particles"/>.
    /// </summary>
    public sealed class ParticleSystem
    {
        public const int MaxControlPoints = 64;
        const float FirstFrameStep = 0.05f;
        const float MinimumFrameTime = 1e-22f;
        const int MaxPreSimulationSteps = 2048;
        static readonly ControlPoint DefaultControlPoint = Vfx.ControlPoint.At(Vector3.Zero);

        public readonly ParticleSystemDefinition Definition;
        public readonly ParticleBuffer Particles;
        public readonly ParticleRandom Random;
        public readonly List<ParticleSystem> Children = new List<ParticleSystem>();
        public ParticleSystem Parent { get; private set; }
        public ParticleSystem Root { get { var r = this; while (r.Parent != null) r = r.Parent; return r; } }
        readonly ControlPoint[] controlPoints = new ControlPoint[MaxControlPoints];
        readonly ControlPoint[] previousPoints = new ControlPoint[MaxControlPoints];
        readonly Dictionary<object, object> state = new Dictionary<object, object>();
        readonly float startDelay;
        readonly int childSlot;
        int maxTouchedCp = -1;
        bool firstFramePending = true;
        bool previousControlPointsValid;
        int particleIdCounter, preSimFrames;
        float requestedAge;
        bool frozen;
        readonly List<int> killEvents = new List<int>();
        public int RestartGeneration { get; private set; }

        /// <summary>Seconds since start, scaled by the simulation rate; negative while a child waits for its delay.</summary>
        public float Age { get; private set; }
        /// <summary>Length of the step being run (VRF CurrentStep); 0 on the first frame.</summary>
        public float FrameTime { get; private set; }
        /// <summary>The step before this one (VRF PreviousStep).</summary>
        public float PreviousStep { get; private set; } = FirstFrameStep;
        public float StepStartAge { get; private set; } = 1e23f;
        public float OperatorTimeBase { get; private set; }
        public bool InEndCap { get; private set; }
        public float EndCapStart { get; private set; } = float.MinValue;
        public bool EmissionStopped { get; private set; }
        /// <summary>Set by SetSimulationRate each step.</summary>
        public float SimulationRate = 1f;
        public bool IsEndCapChild { get; }
        /// <summary>Switched off by a preview tool: not stepped, not drawn, counts as finished.</summary>
        public bool Disabled;
        /// <summary>Optional ground height lookup in Source units (x, y -> z) for world-trace constraints.</summary>
        public Func<float, float, float> GroundHeight;

        public void SetGroundHeight(Func<float, float, float> lookup)
        {
            GroundHeight = lookup;
            for (int i = 0; i < Children.Count; i++)
                Children[i].SetGroundHeight(lookup);
        }
        /// <summary>Parent particles killed in the event being emitted (VRF EmitterEventCount), 0 otherwise.</summary>
        public int EmitterEventCount { get; private set; }
        internal IReadOnlyList<int> ParentKillEvents => Parent?.killEvents;
        /// <summary>Bit mask of fields written so far for the batch being initialized (VRF InitializedFields).</summary>
        public ulong InitializedFields { get; private set; }
        public int ParticleId(int i) => (int)Particles.Floats(Field.ParticleId)[i];

        public ParticleSystem(ParticleSystemDefinition definition, int seed, bool isEndCapChild = false, float startDelay = 0f, int childSlot = 0)
        {
            Definition = definition;
            IsEndCapChild = isEndCapChild;
            this.startDelay = startDelay;
            this.childSlot = childSlot;
            Random = new ParticleRandom(seed);
            Particles = new ParticleBuffer(definition.MaxParticles);
            Particles.SetTrackedInitialMask(definition.InitialFieldsMask);
            definition.ApplyConstants(Particles);
            InitControlPoints(fullInit: true);
            InitRendererStates();
            for (int slot = 0; slot < definition.Children.Count; slot++)
            {
                var child = definition.Children[slot];
                if (child.Definition == null || child.Disabled) continue;
                var c = new ParticleSystem(child.Definition, seed + 129 * (slot + 1), child.EndCap, child.Delay, slot) { Parent = this };
                c.Age = c.IsEndCapChild ? float.MinValue : -c.startDelay;
                Children.Add(c);
            }
        }

        void InitControlPoints(bool fullInit)
        {
            int limit = fullInit ? MaxControlPoints - 1 : maxTouchedCp;
            for (int i = 0; i <= limit; i++)
            {
                previousPoints[i] = controlPoints[i] = Vfx.ControlPoint.At(Vector3.Zero);
                controlPointSet[i] = false;
                controlPointChangeTime[i] = -1f;
                changePending[i] = false;
            }
            maxTouchedCp = -1;
            // VRF's default scale CP is identity until the caller writes it.
            var scaleCps = Definition.ScaleControlPoints;
            for (int i = 0; i < scaleCps.Length; i++)
            {
                int cp = scaleCps[i];
                previousPoints[cp] = controlPoints[cp] = Vfx.ControlPoint.At(Vector3.One);
                if (cp > maxTouchedCp) maxTouchedCp = cp;
            }
        }

        void InitRendererStates()
        {
            for (int i = 0; i < Definition.Renderers.Count; i++)
                Definition.Renderers[i].InitState(this);
        }

        void ResetStates()
        {
            if (state.Count == 0) return;
            List<object> dropKeys = null;
            foreach (var kv in state) { if (kv.Value is IReusableState r) r.Reset(); else (dropKeys ??= new List<object>()).Add(kv.Key); }
            if (dropKeys != null) for (int i = 0; i < dropKeys.Count; i++) state.Remove(dropKeys[i]);
        }

        /// <summary>Resets this system and its children for pooled reuse with a new seed, keeping allocated particle buffers.</summary>
        public void Reset(int seed)
        {
            Random.Reset(seed); Particles.Reset(); ResetStates();
            killEvents.Clear(); indexById.Clear();
            firstFramePending = true; previousControlPointsValid = false;
            particleIdCounter = preSimFrames = RestartGeneration = EmitterEventCount = 0;
            requestedAge = OperatorTimeBase = FrameTime = 0f;
            frozen = InEndCap = EmissionStopped = Disabled = stepping = false;
            Age = IsEndCapChild ? float.MinValue : -startDelay;
            PreviousStep = FirstFrameStep; StepStartAge = 1e23f; EndCapStart = float.MinValue;
            SimulationRate = 1f; GroundHeight = null;
            InitializedFields = 0; CallStamp = 0; InitializingFirst = -1;
            particleNumberBase = particlesCreated = particlesCreatedThisFrame = particlesCreatedThisStep = spawnIndexBase = HighestControlPoint = 0;
            InitControlPoints(fullInit: false);
            InitRendererStates();
            for (int i = 0; i < Children.Count; i++) { var c = Children[i]; c.Reset(seed + 129 * (c.childSlot + 1)); }
        }

        /// <summary>Drops control point model/object references and per-instance function state so pooled systems never retain destroyed scene objects.</summary>
        public void ClearControlPointModels()
        {
            for (int i = 0; i <= HighestControlPoint; i++)
            {
                controlPoints[i].Model = previousPoints[i].Model = null;
                controlPoints[i].ModelObject = previousPoints[i].ModelObject = null;
            }
            ResetStates();
            for (int i = 0; i < Children.Count; i++) Children[i].ClearControlPointModels();
        }

        public ControlPoint ControlPoint(int index) =>
            (uint)index < MaxControlPoints ? controlPoints[index] : DefaultControlPoint;
        readonly bool[] controlPointSet = new bool[MaxControlPoints];

        /// <summary>Whether the control point was ever written (VRF ChangeTime != -1).</summary>
        public bool IsControlPointSet(int index) => (uint)index < MaxControlPoints && controlPointSet[index];

        /// <summary>Highest control point index set from outside (VRF HighestControlPoint).</summary>
        public int HighestControlPoint { get; private set; }

        public ControlPoint PreviousControlPoint(int index) =>
            (uint)index < MaxControlPoints ? previousPoints[index] : DefaultControlPoint;

        /// <summary>Sets a control point here and in every child, as the game does for a whole effect.</summary>
        public void SetControlPoint(int index, ControlPoint cp)
        {
            if ((uint)index >= MaxControlPoints) return;
            if (index > maxTouchedCp) maxTouchedCp = index;
            ref var cur = ref controlPoints[index];
            if (cur.Position != cp.Position || cur.Forward != cp.Forward || cur.Left != cp.Left || cur.Up != cp.Up || !controlPointSet[index])
                StampChange(index);
            cur = cp;
            HighestControlPoint = Math.Max(HighestControlPoint, index);
            controlPointSet[index] = true;
            for (int i = 0; i < Children.Count; i++) Children[i].SetControlPoint(index, cp);
        }

        /// <summary>Binds model/object references without stamping a control point move/orientation change (VRF SetControlPointModel).</summary>
        public void SetControlPointModel(int index, IParticleModel model, IParticleModelObject modelObject)
        {
            if ((uint)index >= MaxControlPoints) return;
            if (index > maxTouchedCp) maxTouchedCp = index;
            HighestControlPoint = Math.Max(HighestControlPoint, index);
            controlPoints[index].Model = model;
            controlPoints[index].ModelObject = modelObject;
            for (int i = 0; i < Children.Count; i++) Children[i].SetControlPointModel(index, model, modelObject);
        }

        /// <summary>VRF ControlPoint.Position setter: writes the position only, here and in every child.</summary>
        public void SetControlPointPosition(int index, Vector3 position)
        {
            if ((uint)index >= MaxControlPoints) return;
            if (index > maxTouchedCp) maxTouchedCp = index;
            if (controlPoints[index].Position != position || !controlPointSet[index]) StampChange(index);
            controlPoints[index].Position = position;
            HighestControlPoint = Math.Max(HighestControlPoint, index);
            controlPointSet[index] = true;
            for (int i = 0; i < Children.Count; i++) Children[i].SetControlPointPosition(index, position);
        }

        /// <summary>VRF ControlPoint.SetOrientation: writes the axes only, here and in every child.</summary>
        public void SetControlPointOrientation(int index, Vector3 forward, Vector3 left, Vector3 up)
        {
            if ((uint)index >= MaxControlPoints) return;
            if (index > maxTouchedCp) maxTouchedCp = index;
            ref var cp = ref controlPoints[index];
            if (cp.Forward != forward || cp.Left != left || cp.Up != up || !controlPointSet[index]) StampChange(index);
            cp.Forward = forward;
            cp.Left = left;
            cp.Up = up;
            HighestControlPoint = Math.Max(HighestControlPoint, index);
            controlPointSet[index] = true;
            for (int i = 0; i < Children.Count; i++) Children[i].SetControlPointOrientation(index, forward, left, up);
        }

        /// <summary>VRF ControlPoint.Orientation setter: forward along <paramref name="direction"/> (zero: the default axes), left and up from VectorVectors.</summary>
        public void SetControlPointDirection(int index, Vector3 direction)
        {
            if (direction == Vector3.Zero) { SetControlPointOrientation(index, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ); return; }
            var forward = Vector3.Normalize(direction);
            Vector3 left, up;
            if (MathF.Abs(forward.X) < 0.001f && MathF.Abs(forward.Y) < 0.001f) { left = Vector3.UnitY; up = new Vector3(-forward.Z, 0f, 0f); }
            else
            {
                var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
                left = -right;
                up = Vector3.Normalize(Vector3.Cross(right, forward));
            }
            SetControlPointOrientation(index, forward, left, up);
        }

        /// <summary>VRF CollectChildStatesInGroup: the direct children whose definition has m_nGroupID <paramref name="groupId"/>, in order.</summary>
        public IEnumerable<ParticleSystem> ChildrenInGroup(int groupId)
        {
            foreach (var child in Children) if (child.Definition.GroupId == groupId) yield return child;
        }

        /// <summary>VRF StepFraction: where <paramref name="time"/> falls in the step being simulated, 1 at its end.</summary>
        public float StepFraction(float time)
        {
            if (FrameTime == 0f || Age == time) return 1f;
            return Math.Clamp((FrameTime - (Age - time)) / FrameTime, 0f, 1f);
        }

        /// <summary>VRF GetPositionAtTime: the control point between its previous and current position.</summary>
        public Vector3 ControlPointPositionAt(int index, float time) =>
            Vector3.Lerp(PreviousControlPoint(index).Position, ControlPoint(index).Position, StepFraction(time));

        /// <summary>VRF GetBasisAtTime: previous axes exactly at the step start, current ones otherwise, position at <paramref name="time"/>.</summary>
        public Matrix4x4 ControlPointTransformAt(int index, float time)
        {
            bool atStepStart = FrameTime != 0f && time == Age - FrameTime;
            var basis = (atStepStart ? PreviousControlPoint(index) : ControlPoint(index)).Rotation;
            basis.Translation = ControlPointPositionAt(index, time);
            return basis;
        }

        void UpdatePreviousControlPoints(float elapsed)
        {
            PreviousStep = elapsed;
            int count = maxTouchedCp + 1;
            if (count > 0) Array.Copy(controlPoints, previousPoints, count);
            previousControlPointsValid = true;
        }

        /// <summary>State a function or input keeps per system instance (emitter accumulators, input seeds...).</summary>
        public T State<T>(object owner) where T : class, new()
        {
            if (!state.TryGetValue(owner, out var s)) state[owner] = s = new T();
            return (T)s;
        }

        internal bool TryState<T>(object owner, out T value) where T : class
        {
            if (state.TryGetValue(owner, out var raw) && raw is T typed) { value = typed; return true; }
            value = null;
            return false;
        }

        internal void ResetState(object owner)
        {
            if (state.TryGetValue(owner, out var v) && v is IReusableState r) r.Reset();
            else state.Remove(owner);
        }

        public void Restart()
        {
            preSimFrames = 0;
            frozen = false;
            RestartGeneration++;
            if (IsEndCapChild) { Age = float.MinValue; requestedAge = 0f; OperatorTimeBase = 0f; }
            else { OperatorTimeBase = Age; requestedAge = Age; }
            InEndCap = EmissionStopped = false;
            foreach (var f in Definition.PreEmissionOperators) f.Restart(this);
            foreach (var f in Definition.Emitters) f.Restart(this);
            foreach (var f in Definition.Initializers) f.Restart(this);
            foreach (var f in Definition.Operators) f.Restart(this);
            foreach (var f in Definition.ForceGenerators) f.Restart(this);
            foreach (var f in Definition.Constraints) f.Restart(this);
            foreach (var f in Definition.Renderers) f.Restart(this);
            foreach (var child in Children) child.Restart();
        }

        /// <summary>Counts function calls (VRF ParticleRandom.BeginFunctionCall): varying random inputs draw once per call.</summary>
        public long CallStamp { get; private set; }
        internal void BeginFunctionCall() => CallStamp++;

        /// <summary>The first index of the batch being initialized, -1 outside initialization (VRF InitializedFirst).</summary>
        public int InitializingFirst { get; private set; } = -1;
        int particleNumberBase;
        /// <summary>VRF ParticleNumber: the particle's ordinal among those created, during initialization.</summary>
        public int ParticleNumber(int index) => particleNumberBase + index;

        readonly float[] controlPointChangeTime = new float[MaxControlPoints];
        /// <summary>VRF ControlPoint.ChangeTime: the age the point's position last changed, -1 if never written.</summary>
        public float ControlPointChangeTime(int index) => (uint)index < MaxControlPoints ? controlPointChangeTime[index] : -1f;

        readonly bool[] changePending = new bool[MaxControlPoints];
        bool stepping;

        /// <summary>
        /// A change made by a function during a step is stamped now (VRF Stamp). One made from outside
        /// between steps is stamped again at the start of the next step, after the age advances: Dota
        /// moves attached points at the start of the frame, so an effect following a moving entity sees
        /// change age 0 (ikki_shura_afterimage emits only below 0.01 s), which VRF's order never reaches
        /// at 60 fps.
        /// </summary>
        void StampChange(int c)
        {
            if (c > maxTouchedCp) maxTouchedCp = c;
            controlPointChangeTime[c] = Age;
            if (!stepping) changePending[c] = true;
        }

        public float ParticleAge(int i) => Age - Particles.Floats(Field.CreationTime)[i];

        public float NormalizedAge(int i)
        {
            var lives = Particles.TryFloats(Field.LifeDuration);
            float life = lives != null ? lives[i] : Particles.ConstantFloats[(int)Field.LifeDuration];
            return life > 0f ? Math.Clamp(ParticleAge(i) / life, 0f, 1f) : 1f;
        }

        /// <summary>VRF PlayEndCap: stops emission and starts end-cap behaviour and end-cap children.</summary>
        public void EndCap() => StopEmission(removeAllParticles: false, playEndCap: true);

        internal void StopEmission(bool removeAllParticles, bool playEndCap)
        {
            if (frozen)
            {
                frozen = false;
                removeAllParticles = true;
                playEndCap = false;
            }
            EmissionStopped = true;
            if (firstFramePending && !removeAllParticles && Age >= 0f) SimulateFirstFrame();
            foreach (var e in Definition.Emitters) e.StopEmission(this);
            if (removeAllParticles) Particles.Clear();
            if (!IsEndCapChild || playEndCap) InEndCap = true;
            if (playEndCap) EndCapStart = Age;
            foreach (var child in Children)
            {
                if (!child.IsEndCapChild || !playEndCap) { child.StopEmission(removeAllParticles, playEndCap); continue; }
                child.Age = 0f;
                child.requestedAge = 0f;
                child.EndCapStart = 0f;
                child.EnterEndCap();
            }
        }

        void EnterEndCap()
        {
            InEndCap = true;
            foreach (var child in Children) child.EnterEndCap();
        }

        /// <summary>VRF HasFinishedEmitting: no emitter can create more and (unless <paramref name="emissionEndIsEnough"/>) every particle dies this step.</summary>
        public bool HasFinishedEmitting(bool emissionEndIsEnough, bool includeChildren)
        {
            if (IsEndCapChild) return true;
            foreach (var e in Definition.Emitters)
                if (e.MayCreateMoreParticles(this)) return false;
            if (!emissionEndIsEnough && Particles.Count > 0)
            {
                var created = Particles.Floats(Field.CreationTime);
                var lives = Particles.Floats(Field.LifeDuration);
                int dying = 0;
                for (int i = 0; i < Particles.Count; i++)
                    if (Age - created[i] + FrameTime > lives[i]) dying++;
                if (dying < Particles.Count) return false;
            }
            if (includeChildren)
                foreach (var child in Children)
                    if (!child.Disabled && !child.HasFinishedEmitting(emissionEndIsEnough, includeChildren: true))
                        return false;
            return true;
        }

        /// <summary>VRF IsFinished: nothing alive in the tree and no emitter may create more.</summary>
        public bool IsFinished
        {
            get
            {
                if (Disabled) return true;
                if (firstFramePending || Age <= 0f) return false;
                if (Particles.Count > 0) return false;
                var emitters = Definition.Emitters;
                for (int i = 0; i < emitters.Count; i++) if (emitters[i].MayCreateMoreParticles(this)) return false;
                for (int i = 0; i < Children.Count; i++)
                {
                    var child = Children[i];
                    if (child.IsEndCapChild && !child.InEndCap) continue;
                    if (!child.IsFinished) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// VRF Update: advances the effect by one frame, scaled by the root's simulation rate (set by
        /// C_OP_SetSimulationRate); children run on the root's scaled time, as in VRF.
        /// </summary>
        public void Step(float frameTime) => SimulateInternal(frameTime * SimulationRate);

        void SimulateInternal(float frameTime)
        {
            if (Disabled || frozen) return;
            if (Age < 0f)
            {
                if (frameTime >= MinimumFrameTime && Age != float.MinValue) { Age += frameTime; UpdatePreviousControlPoints(frameTime); }
                return;
            }

            if (firstFramePending && Definition.PreSimulationTime > 0f) { PreSimulate(Definition.PreSimulationTime); return; }
            if (firstFramePending) SimulateFirstFrame();
            if (frameTime < MinimumFrameTime) return;
            SimulateFrame(frameTime);
        }

        void SimulateFrame(float frameTime)
        {
            var d = Definition;
            float requested = frameTime;
            if (d.MaximumSimTime != 0f && preSimFrames <= d.MinimumFrames)
            {
                if (Age + frameTime > d.MaximumSimTime) requested = Math.Max(d.MinimumSimTime, d.MaximumSimTime - Age);
                preSimFrames++;
            }
            float remaining = Math.Min(requested, d.MaximumTimeStep * 10f);
            requestedAge += remaining;
            if (d.MinimumTimeStep > 0f && requestedAge >= StepStartAge && Age > requestedAge) remaining = 0f;
            while (remaining > 0f)
            {
                float step = remaining > d.MaximumTimeStep ? d.MaximumTimeStep : d.MinimumTimeStep > remaining ? d.MinimumTimeStep : remaining;
                remaining -= step;
                SimulateStep(step);
            }
            foreach (var child in Children) child.SimulateInternal(frameTime);
            particlesCreated += particlesCreatedThisFrame;
            particlesCreatedThisFrame = 0;
            UpdatePreviousControlPoints(frameTime);
            if (Age > d.StopSimulationAfterTime) frozen = true;
        }

        /// <summary>
        /// VRF SkipToTime on the first frame: the clock jumps to m_flPreSimulationTime, then emitters
        /// resimulate the time before it (a continuous emitter its last 4 s) in whole maximum steps
        /// (VRF Resimulate), and children skip to time - startDelay.
        /// </summary>
        void PreSimulate(float time)
        {
            if (time <= Age || Age == float.MinValue) return;
            if (firstFramePending) SimulateFirstFrame();
            UpdatePreviousControlPoints(time - Age);
            Age = time;
            requestedAge = time;
            float from = time;
            foreach (var e in Definition.Emitters)
            {
                float start = e.ResimulateFrom(this, time);
                if (start < from) from = start;
            }
            if (from < time)
            {
                float maxStep = Definition.MaximumTimeStep;
                float floor = time - MaxPreSimulationSteps * maxStep;
                float t = Math.Max(0f, Math.Max(from, floor));
                requestedAge = t;
                for (int steps = 0; steps < MaxPreSimulationSteps && time > t; steps++)
                {
                    Age = t;
                    SimulateFrame(maxStep);
                    float next = t + maxStep;
                    if (next <= t) break;
                    t = next;
                }
            }
            foreach (var child in Children)
                if (!child.Disabled && (!child.IsEndCapChild || InEndCap))
                    child.PreSimulate(time - child.startDelay);
        }

        void SimulateStep(float step)
        {
            if (FrameTime != 0f) PreviousStep = FrameTime;
            StepStartAge = Age;
            Age += step;
            FrameTime = step;
            stepping = true;
            for (int c = 0; c <= HighestControlPoint; c++)
                if (changePending[c]) { controlPointChangeTime[c] = Age; changePending[c] = false; }

            Random.ResetOperatorOffset();
            foreach (var op in Definition.PreEmissionOperators)
            {
                if (op.RunOnce) continue;
                BeginFunctionCall();
                float k = op.Strength(this);
                if (k <= 0f) continue;
                op.Operate(this, k);
                Random.AdvanceOperatorOffset();
            }

            Emit(forKillEvent: false);

            Random.ResetOperatorOffset();
            if (Particles.Count > 0)
            {
                foreach (var op in Definition.Operators)
                {
                    BeginFunctionCall();
                    float k = op.Strength(this);
                    if (k <= 0f) continue;
                    op.Operate(this, k);
                    ApplyKills();
                    if (Particles.Count == 0) break;
                    Random.AdvanceOperatorOffset();
                }
            }
            foreach (var r in Definition.Renderers) { BeginFunctionCall(); r.Simulate(this); }
            stepping = false;
        }

        void SimulateFirstFrame()
        {
            firstFramePending = false;
            FrameTime = 0f;
            StepStartAge = 1e23f;
            preSimFrames = 0;
            if (!previousControlPointsValid) UpdatePreviousControlPoints(FirstFrameStep);
            Random.ResetOperatorOffset();
            foreach (var op in Definition.PreEmissionOperators)
            {
                BeginFunctionCall();
                float k = op.Strength(this);
                if (k > 0f) { op.Operate(this, k); UpdatePreviousControlPoints(FirstFrameStep); }
                Random.AdvanceOperatorOffset();
            }
            int initial = Math.Min(Definition.InitialParticles, Definition.MaxParticles);
            int first = Particles.Count;
            for (int i = 0; i < initial; i++) AddParticle(Age);
            InitializeNewParticles(first, Particles.Count - first, 0, -1);
        }

        void Emit(bool forKillEvent)
        {
            particlesCreatedThisStep = 0;
            foreach (var e in Definition.Emitters)
            {
                if (e.EmitsOnParentKill != forKillEvent) continue;
                BeginFunctionCall();
                float k = e.Strength(this);
                if (k <= 0f) continue;
                int first = Particles.Count;
                e.Emit(this, k);
                int count = Particles.Count - first;
                InitializeNewParticles(first, count, 1UL << (int)Field.CreationTime, e.Index);
                particlesCreatedThisStep += count;
                if (!forKillEvent) particlesCreatedThisFrame += count;
            }
        }

        /// <summary>Called by emitters: adds one particle created at <paramref name="creationTime"/>.</summary>
        public void AddParticle(float creationTime)
        {
            int i = Particles.Add();
            if (i >= 0) Particles.Floats(Field.CreationTime)[i] = creationTime;
        }

        /// <summary>Free slots for emitters (VRF FreeSlots).</summary>
        public int FreeSlots => Particles.Capacity - Particles.Count;

        int particlesCreated, particlesCreatedThisFrame, particlesCreatedThisStep, spawnIndexBase;

        /// <summary>How many particles this system created before particle <paramref name="index"/> (VRF SpawnIndex).</summary>
        public int SpawnIndex(int index) => spawnIndexBase + index;

        void InitializeNewParticles(int first, int count, ulong written, int emitterIndex)
        {
            if (count <= 0) return;
            var d = Definition;
            spawnIndexBase = particlesCreated - first;
            particleNumberBase = particlesCreated + particlesCreatedThisStep - first;
            InitializingFirst = first;
            var ids = Particles.Floats(Field.ParticleId);
            for (int i = 0; i < count; i++) ids[first + i] = (particleIdCounter + i + Random.Seed) & 0xFFF;
            foreach (var init in d.Initializers)
            {
                if (init.AssociatedEmitterIndex != -1 && init.AssociatedEmitterIndex != emitterIndex) continue;
                BeginFunctionCall();
                if (init.Strength(this) <= 0f) continue;
                ulong fields = init.WrittenFields;
                // Below behavior version 6 the first writer of an attribute wins.
                if (d.BehaviorVersion < 6 && (d.FirstMultipleOverride < 0 || init.DefinitionIndex < d.FirstMultipleOverride)
                    && (fields & ~written) == 0) continue;
                InitializedFields = written;
                init.Initialize(this, first);
                written |= fields;
            }
            InitializedFields = 0;
            InitializingFirst = -1;
            particleIdCounter += ((first + count + 3) & ~3) - first;
            Particles.SaveInitial(first);
            foreach (var r in d.Renderers) if (r is FunctionRenderer fr) fr.InitializeParticles(this, first);
        }

        /// <summary>True when an initializer may still write <paramref name="f"/> for this batch (VRF IsUnwritten).</summary>
        public bool IsUnwritten(Field f) => (InitializedFields & (1UL << (int)f)) == 0;

        /// <summary>Removes particles killed by the operator that just ran and tells listening children (VRF ApplyKills).</summary>
        void ApplyKills()
        {
            if (!Particles.HasKills) return;
            if (!Definition.HasKillListeningChildren)
            {
                Particles.PruneKilled(false);
            }
            else
            {
                killEvents.Clear();
                Particles.SortedKills(killEvents);
                for (int i = 0; i < Children.Count; i++)
                {
                    var child = Children[i];
                    if (!child.Disabled && child.Definition.EmitsOnParentKill)
                    {
                        child.EmitterEventCount = killEvents.Count;
                        child.Emit(forKillEvent: true);
                        child.EmitterEventCount = 0;
                    }
                }
                Particles.PruneKilled(true);
            }
            RebindChildParents();
        }

        readonly Dictionary<int, int> indexById = new Dictionary<int, int>();

        /// <summary>
        /// VRF RebindChildParents: points each child particle's ParentParticleIndex back at its parent
        /// after this system's particles moved; a child whose parent is gone gets ParentParticleId int.MinValue.
        /// </summary>
        void RebindChildParents()
        {
            if (Children.Count == 0) return;
            bool built = false;
            for (int c = 0; c < Children.Count; c++)
            {
                var child = Children[c];
                if (child.Particles.Count == 0 || !child.Particles.HasField(Field.ParentParticleId)) continue;
                var ids = child.Particles.Floats(Field.ParentParticleId);
                var indices = child.Particles.Floats(Field.ParentParticleIndex);
                for (int i = 0; i < child.Particles.Count; i++)
                {
                    if (ids[i] == int.MinValue) continue;
                    if (!built)
                    {
                        indexById.Clear();
                        for (int p = 0; p < Particles.Count; p++) indexById.TryAdd(ParticleId(p), p);
                        built = true;
                    }
                    if (indexById.TryGetValue((int)ids[i], out int index)) indices[i] = index;
                    else ids[i] = int.MinValue;
                }
            }
        }
    }
}
