using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>Typed reads of one .vpcf object (a function or an input block), with defaults.</summary>
    public readonly struct Kv
    {
        public readonly Dictionary<string, object> Data;
        public Kv(Dictionary<string, object> data) { Data = data ?? new Dictionary<string, object>(); }

        public bool Has(string key) { KvAudit.Mark(Data, key); return Data.ContainsKey(key); }
        public object Raw(string key) { KvAudit.Mark(Data, key); return Data.TryGetValue(key, out var v) ? v : null; }

        /// <summary>A field the port deliberately does not use; the reason stays in the code and the field leaves the audit.</summary>
        public void Ignore(string key, string reason) => KvAudit.MarkIgnored(Data, key);
        public float Float(string key, float def = 0f) => Raw(key) is double d ? (float)d : def;
        public int Int(string key, int def = 0) => Raw(key) is double d ? (int)d : def;
        public bool Bool(string key, bool def = false) => Raw(key) is bool b ? b : def;
        public string Str(string key, string def = null) => Raw(key) as string ?? def;
        public Vfx.Field Field(string key, Vfx.Field def)
        {
            var f = Raw(key) is double d ? (Vfx.Field)(int)d : def;
            ParticleSystemDefinition.RecordField(f);
            return f;
        }
        /// <summary>An enum stored by its Source name ("PARTICLE_...") or by number; the C# enum spells the Source names.</summary>
        public T Enum<T>(string key, T def) where T : struct, System.Enum => Raw(key) switch
        {
            string s when System.Enum.TryParse(s, out T v) => v,
            double d => (T)System.Enum.ToObject(typeof(T), (int)d),
            _ => def,
        };
        public Kv Sub(string key) => new Kv(Raw(key) as Dictionary<string, object>);
        /// <summary>The key's nested object, or null when it is absent (VRF GetSubCollection).</summary>
        public Kv? SubOrNull(string key) => Raw(key) is Dictionary<string, object> d ? new Kv(d) : (Kv?)null;
        public List<object> List(string key) => Raw(key) as List<object> ?? new List<object>();

        public Vector3 Vec(string key, Vector3 def = default)
        {
            if (!(Raw(key) is List<object> l) || l.Count < 3) return def;
            return new Vector3(N(l[0]), N(l[1]), N(l[2]));
        }

        /// <summary>A 0–255 RGB triple as a 0–1 color.</summary>
        public Vector3 Color(string key, Vector3 def) => Has(key) ? Vec(key) / 255f : def;

        static float N(object o) => o is double d ? (float)d : 0f;

        /// <summary>VRF NumberProvider: an input block, a bare number, or <paramref name="def"/> (also for PF_TYPE_INVALID).</summary>
        public Vfx.FloatInput FloatInput(string key, float def) => Raw(key) switch
        {
            Dictionary<string, object> d when new Kv(d).Str("m_nType", "PF_TYPE_LITERAL") == "PF_TYPE_INVALID" => Vfx.FloatInput.Literal(def),
            Dictionary<string, object> d => new Vfx.FloatInput(new Kv(d)),
            double v => Vfx.FloatInput.Literal((float)v),
            _ => Vfx.FloatInput.Literal(def),
        };

        /// <summary>VRF TransformInput: a dictionary input, a bare control point number (older content), or <paramref name="def"/>.</summary>
        public Vfx.TransformInput TransformInput(string key, Vfx.TransformInput def) => Raw(key) switch
        {
            Dictionary<string, object> d => new Vfx.TransformInput(new Kv(d)),
            double v => Vfx.TransformInput.ControlPoint(Math.Clamp((int)v, 0, Vfx.ParticleSystem.MaxControlPoints - 1), true),
            _ => def,
        };

        public Vfx.VectorInput VectorInput(string key, Vector3 def) => Raw(key) switch
        {
            Dictionary<string, object> d => new Vfx.VectorInput(new Kv(d)),
            List<object> _ => Vfx.VectorInput.Literal(Vec(key)),
            _ => Vfx.VectorInput.Literal(def),
        };

        public Vfx.VectorInput VectorInput(string key, Vfx.VectorInput def) => Raw(key) switch
        {
            Dictionary<string, object> d => new Vfx.VectorInput(new Kv(d)),
            List<object> _ => Vfx.VectorInput.Literal(Vec(key)),
            _ => def,
        };
    }

    /// <summary>VRF AttributeMapping: what an input does to its raw value (m_nMapType, m_nInputMode).</summary>
    public sealed class AttributeMapping
    {
        enum Map : byte { Direct, Mult, Remap, RemapBiased, Curve, Notched, Round, Min, Max, Mod }
        enum RoundType : byte { Nearest, Floor, Ceil, Invalid }
        internal enum BiasType : byte { Standard, Exponential, Gain, Invalid }

        readonly Map map;
        readonly bool looped;
        readonly RoundType round = RoundType.Nearest;
        readonly BiasType biasType = BiasType.Standard;
        readonly float mult = 1f, in0, in1 = 1f, out0, out1 = 1f, notchMin, notchMax = 1f, notchOut, notchIn = 1f, biasParameter, compare;
        readonly Curve curve;
        public static readonly AttributeMapping Identity = new AttributeMapping();

        AttributeMapping() { }

        public AttributeMapping(Kv kv)
        {
            looped = kv.Str("m_nInputMode") == "PF_INPUT_MODE_LOOPED";
            switch (kv.Str("m_nMapType", "PF_MAP_TYPE_DIRECT"))
            {
                case "PF_MAP_TYPE_MULT": map = Map.Mult; mult = kv.Float("m_flMultFactor", 1f); break;
                case "PF_MAP_TYPE_REMAP":
                case "PF_MAP_TYPE_REMAP_BIASED":
                    map = kv.Str("m_nMapType") == "PF_MAP_TYPE_REMAP" ? Map.Remap : Map.RemapBiased;
                    in0 = kv.Float("m_flInput0"); in1 = kv.Float("m_flInput1", 1f);
                    out0 = kv.Float("m_flOutput0"); out1 = kv.Float("m_flOutput1", 1f);
                    biasType = ParseBiasType(kv.Str("m_nBiasType", "PF_BIAS_TYPE_STANDARD"));
                    biasParameter = kv.Float("m_flBiasParameter");
                    break;
                case "PF_MAP_TYPE_CURVE": map = Map.Curve; curve = new Curve(kv.Sub("m_Curve"), looped); break;
                case "PF_MAP_TYPE_NOTCHED":
                    map = Map.Notched;
                    float a = kv.Float("m_flNotchedRangeMin"), b = kv.Float("m_flNotchedRangeMax", 1f);
                    notchMin = Math.Min(a, b); notchMax = Math.Max(a, b);
                    notchOut = kv.Float("m_flNotchedOutputOutside"); notchIn = kv.Float("m_flNotchedOutputInside", 1f);
                    break;
                case "PF_MAP_TYPE_ROUND":
                    map = Map.Round;
                    if (kv.Has("m_nRoundType"))
                        round = kv.Str("m_nRoundType", "PF_ROUND_TYPE_INVALID") switch
                        {
                            "PF_ROUND_TYPE_NEAREST" => RoundType.Nearest,
                            "PF_ROUND_TYPE_FLOOR" => RoundType.Floor,
                            "PF_ROUND_TYPE_CEIL" => RoundType.Ceil,
                            _ => RoundType.Invalid,
                        };
                    break;
                case "PF_MAP_TYPE_MIN": map = Map.Min; compare = kv.Float("m_flCompareValue"); break;
                case "PF_MAP_TYPE_MAX": map = Map.Max; compare = kv.Float("m_flCompareValue"); break;
                case "PF_MAP_TYPE_MOD": map = Map.Mod; compare = kv.Float("m_flCompareValue"); break;
                default: map = Map.Direct; break;
            }
        }

        public float Apply(float value)
        {
            switch (map)
            {
                case Map.Mult: return value * mult;
                case Map.Remap: return ClampOut(PMath.Lerp(out0, out1, RemapFraction(value)));
                case Map.RemapBiased: return ClampOut(PMath.Lerp(out0, out1, BiasFromParameter(Math.Min(RemapFraction(value), 1f), biasParameter, biasType)));
                case Map.Curve: return curve.Evaluate(value);
                case Map.Notched: return value >= notchMin && value <= notchMax ? notchIn : notchOut;
                case Map.Round:
                    return round switch
                    {
                        RoundType.Nearest => MathF.Round(value),
                        RoundType.Floor => MathF.Floor(value),
                        RoundType.Ceil => MathF.Ceiling(value),
                        _ => value,
                    };
                case Map.Min: return Math.Min(value, compare);
                case Map.Max: return Math.Max(value, compare);
                case Map.Mod: return compare == 0f ? value : value - MathF.Truncate(value / compare) * compare;
                default: return value;
            }
        }

        float RemapFraction(float value)
        {
            if (looped && in1 != 0f) value = in1 * (value / in1 - MathF.Floor(value / in1));
            float range = in1 - in0;
            return range == 0f ? (in0 <= value ? 1f : 0f) : (value - in0) / range;
        }

        // Order-independent clamp (VRF MathUtils.Clamp).
        float ClampOut(float v) => out0 > out1 ? Math.Min(Math.Max(v, out1), out0) : Math.Min(Math.Max(v, out0), out1);

        public bool TryGetSteadyState(out float time, out float value)
        {
            time = 0f; value = 0f;
            if (looped) return false;
            switch (map)
            {
                case Map.Remap: case Map.RemapBiased: time = in1; value = out1; return true;
                case Map.Curve: return curve.TryGetEnd(out time, out value);
                case Map.Notched: time = notchMax; value = notchOut; return true;
                case Map.Min: time = compare; value = compare; return true;
                default: return false;
            }
        }

        internal static BiasType ParseBiasType(string type) => type switch
        {
            "PF_BIAS_TYPE_STANDARD" => BiasType.Standard,
            "PF_BIAS_TYPE_EXPONENTIAL" => BiasType.Exponential,
            "PF_BIAS_TYPE_GAIN" => BiasType.Gain,
            _ => BiasType.Invalid,
        };

        /// <summary>VRF ParticleMath.BiasFromParameter.</summary>
        public static float BiasFromParameter(float x, float parameter, string type) =>
            BiasFromParameter(x, parameter, ParseBiasType(type));

        internal static float BiasFromParameter(float x, float parameter, BiasType type)
        {
            if (type == BiasType.Exponential)
            {
                float exponent = parameter >= 0f ? 1f - PMath.Saturate(parameter) : 20f - PMath.Saturate(parameter + 1f) * 19f;
                if (exponent <= 0f) return 1f;
                if (x <= 0f) return 0f;
                if (x >= 1f) return 1f;
                return MathF.Pow(x, Math.Min(exponent, 20f));
            }
            if (type != BiasType.Standard && type != BiasType.Gain) return 0f;
            float bias = PMath.Saturate((parameter + 1f) * 0.5f);
            if (bias <= 0f) return 0f;
            if (bias >= 1f) return 1f;
            if (type == BiasType.Gain)
                return x < 0.5f ? PMath.Bias(x + x, bias) * 0.5f : 1f - PMath.Bias(2f - x - x, bias) * 0.5f;
            return PMath.Bias(x, bias);
        }
    }

    /// <summary>CParticleFloatInput, ported from VRF INumberProvider (the types this game's effects use and their neighbours).</summary>
    public sealed class FloatInput
    {
        enum Kind
        {
            Literal, Random, CollectionAge, EndCapAge, ControlPointComponent, DetailLevel, ParticleAge, ParticleAgeNormalized,
            ParticleFloat, ParticleInitialFloat, ParticleVectorComponent, ParticleInitialVectorComponent, ParticleSpeed,
            ParticleNumber, ParticleNumberNormalized, ControlPointSpeed, ControlPointChangeAge, ControlPointIsSet, ControlPointDistance,
        }

        const int SignFlipOffset = 37;
        readonly Kind kind;
        readonly float literal, randomMin, randomMax, biasParameter;
        readonly bool varying, signFlip, biased, reverseOrder;
        readonly bool isScalar, isAngle, isInteger, isVector;
        readonly AttributeMapping.BiasType biasType = AttributeMapping.BiasType.Standard;
        readonly int controlPoint, component;
        readonly int stateSlot = -1;
        readonly Field attribute;
        readonly float[] lods;
        readonly AttributeMapping mapping = AttributeMapping.Identity;
        /// <summary>True when evaluating this input can vary across particles in a single step.</summary>
        public readonly bool IsPerParticle;
        sealed class Seed : IReusableState
        {
            public bool Drawn;
            public int Value, RestartGeneration = -1;
            public long CallStamp = -1;
            public int Block = int.MinValue;
            public float Varying;
            public void Reset() { Drawn = false; Value = 0; RestartGeneration = -1; CallStamp = -1; Block = int.MinValue; Varying = 0f; }
        }

        /// <summary>The m_nType this input reads, for the unsupported-feature report.</summary>
        public readonly string Type;
        public static readonly HashSet<string> Unsupported = new HashSet<string>();

        FloatInput(float value) { kind = Kind.Literal; literal = value; Type = "PF_TYPE_LITERAL"; }
        public static FloatInput Literal(float value) => new FloatInput(value);

        public FloatInput(Kv kv)
        {
            Type = kv.Str("m_nType", "PF_TYPE_LITERAL");
            switch (Type)
            {
                case "PF_TYPE_LITERAL": kind = Kind.Literal; literal = kv.Float("m_flLiteralValue"); return;
                case "PF_TYPE_RANDOM_UNIFORM":
                case "PF_TYPE_RANDOM_BIASED":
                    kind = Kind.Random;
                    IsPerParticle = true;
                    stateSlot = ParticleSystemDefinition.AllocStateSlot();
                    randomMin = kv.Float("m_flRandomMin");
                    randomMax = kv.Float("m_flRandomMax", 1f);
                    signFlip = kv.Bool("m_bHasRandomSignFlip");
                    varying = kv.Str("m_nRandomMode", "PF_RANDOM_MODE_CONSTANT") == "PF_RANDOM_MODE_VARYING";
                    biased = Type == "PF_TYPE_RANDOM_BIASED";
                    if (biased) { biasParameter = kv.Float("m_flBiasParameter"); biasType = AttributeMapping.ParseBiasType(kv.Str("m_nBiasType", "PF_BIAS_TYPE_STANDARD")); }
                    return;
                case "PF_TYPE_PARTICLE_DETAIL_LEVEL":
                    kind = Kind.DetailLevel;
                    lods = new[] { kv.Float("m_flLOD0"), kv.Float("m_flLOD1"), kv.Float("m_flLOD2"), kv.Float("m_flLOD3") };
                    return;
                case "PF_TYPE_COLLECTION_AGE": kind = Kind.CollectionAge; break;
                case "PF_TYPE_ENDCAP_AGE": kind = Kind.EndCapAge; break;
                case "PF_TYPE_CONTROL_POINT_COMPONENT": kind = Kind.ControlPointComponent; break;
                case "PF_TYPE_PARTICLE_AGE": kind = Kind.ParticleAge; break;
                case "PF_TYPE_PARTICLE_AGE_NORMALIZED": kind = Kind.ParticleAgeNormalized; break;
                case "PF_TYPE_PARTICLE_FLOAT": kind = Kind.ParticleFloat; break;
                case "PF_TYPE_PARTICLE_INITIAL_FLOAT": kind = Kind.ParticleInitialFloat; break;
                case "PF_TYPE_PARTICLE_VECTOR_COMPONENT": kind = Kind.ParticleVectorComponent; break;
                case "PF_TYPE_PARTICLE_INITIAL_VECTOR_COMPONENT": kind = Kind.ParticleInitialVectorComponent; break;
                case "PF_TYPE_PARTICLE_SPEED": kind = Kind.ParticleSpeed; break;
                case "PF_TYPE_PARTICLE_NUMBER": kind = Kind.ParticleNumber; break;
                case "PF_TYPE_PARTICLE_NUMBER_NORMALIZED": kind = Kind.ParticleNumberNormalized; break;
                case "PF_TYPE_CONTROL_POINT_SPEED": kind = Kind.ControlPointSpeed; break;
                case "PF_TYPE_CONTROL_POINT_CHANGE_AGE": kind = Kind.ControlPointChangeAge; break;
                case "PF_TYPE_CONTROL_POINT_IS_SET": kind = Kind.ControlPointIsSet; break;
                case "PF_TYPE_CONTROL_POINT_DISTANCE": kind = Kind.ControlPointDistance; break;
                default:
                    // VRF: unsupported types read as their literal value.
                    kind = Kind.Literal; literal = kv.Float("m_flLiteralValue"); Unsupported.Add(Type); return;
            }
            mapping = new AttributeMapping(kv);
            controlPoint = kv.Int("m_nControlPoint");
            component = kv.Int("m_nVectorComponent");
            attribute = kind == Kind.ParticleVectorComponent || kind == Kind.ParticleInitialVectorComponent
                ? kv.Field("m_nVectorAttribute", Field.Color) : kv.Field("m_nScalarAttribute", Field.Radius);
            if (kind == Kind.ParticleInitialFloat || kind == Kind.ParticleInitialVectorComponent)
                ParticleSystemDefinition.RecordInitialField(attribute);
            isScalar = Fields.IsScalar(attribute);
            isAngle = Fields.IsAngle(attribute);
            isInteger = Fields.IsInteger(attribute);
            isVector = Fields.IsVector(attribute);
            IsPerParticle = kind == Kind.ParticleAge || kind == Kind.ParticleAgeNormalized || kind == Kind.ParticleFloat
                || kind == Kind.ParticleInitialFloat || kind == Kind.ParticleVectorComponent || kind == Kind.ParticleInitialVectorComponent
                || kind == Kind.ParticleSpeed || kind == Kind.ParticleNumber || kind == Kind.ParticleNumberNormalized
                || kind == Kind.ControlPointDistance;
            reverseOrder = kv.Bool("m_bReverseOrder");
        }

        public bool IsLiteral => kind == Kind.Literal;
        public bool IsCollectionAge => kind == Kind.CollectionAge;

        /// <summary>Evaluated as if the system were <paramref name="age"/> seconds old (collection-age inputs).</summary>
        public float AtAge(float age) => mapping.Apply(age);

        /// <summary>VRF TryGetSteadyState: literals, and collection/end-cap age through a mapping that flattens out.</summary>
        public bool TryGetSteadyState(out float time, out float value)
        {
            time = 0f; value = 0f;
            if (kind == Kind.Literal) { value = literal; return true; }
            if (kind == Kind.DetailLevel) { value = lods[3]; return true; }
            if (kind == Kind.CollectionAge || kind == Kind.EndCapAge) return mapping.TryGetSteadyState(out time, out value);
            return false;
        }

        /// <summary>Value for the whole system (emitters, renderers) when <paramref name="i"/> is -1, else for particle i.</summary>
        public float Eval(ParticleSystem s, int i = -1)
        {
            switch (kind)
            {
                case Kind.Literal: return literal;
                case Kind.Random: return Random(s, i);
                case Kind.DetailLevel: return lods[3]; // VRF's default detail level is ULTRA
                case Kind.CollectionAge: return mapping.Apply(s.Age);
                case Kind.EndCapAge: return mapping.Apply(s.InEndCap ? s.Age - s.EndCapStart : 0f);
                case Kind.ControlPointComponent: return mapping.Apply(Component(s.ControlPointRef(controlPoint).Position, component));
                case Kind.ControlPointSpeed:
                {
                    float step = s.FrameTime == 0f ? 0.1f : s.FrameTime;
                    return mapping.Apply(Vector3.Distance(s.ControlPointRef(controlPoint).Position, s.PreviousControlPointRef(controlPoint).Position) / step);
                }
                case Kind.ControlPointChangeAge: return mapping.Apply(s.Age - s.ControlPointChangeTime(controlPoint));
                case Kind.ControlPointIsSet: return mapping.Apply(s.IsControlPointSet(controlPoint) ? 1f : 0f);
            }
            if (i < 0) return 0f; // VRF: per-particle inputs read 0 for the whole system
            var b = s.Particles;
            switch (kind)
            {
                case Kind.ParticleAge: return mapping.Apply(s.ParticleAge(i));
                case Kind.ParticleAgeNormalized:
                {
                    float life = b.Floats(Field.LifeDuration)[i];
                    return mapping.Apply(life <= 0f ? 0f : s.ParticleAge(i) / life);
                }
                case Kind.ParticleFloat: return mapping.Apply(isScalar ? ReadScalar(b.Floats(attribute)[i]) : 0f);
                case Kind.ParticleInitialFloat:
                    return mapping.Apply(isScalar ? ReadScalar((s.InitializingFirst >= 0 ? b.Floats(attribute) : b.InitialFloats(attribute))[i]) : 0f);
                case Kind.ParticleVectorComponent: return mapping.Apply(isVector ? Component(b.Vectors(attribute)[i], component) : 0f);
                case Kind.ParticleInitialVectorComponent:
                    return mapping.Apply(isVector ? Component((s.InitializingFirst >= 0 ? b.Vectors(attribute) : b.InitialVectors(attribute))[i], component) : 0f);
                case Kind.ParticleSpeed:
                {
                    var v = s.FrameTime > 0f ? (b.Vectors(Field.Position)[i] - b.Vectors(Field.PositionPrevious)[i]) / s.FrameTime : Vector3.Zero;
                    return mapping.Apply(v.Length());
                }
                case Kind.ParticleNumber:
                {
                    int place = s.InitializingFirst >= 0 ? i - s.InitializingFirst : i;
                    if (reverseOrder) return mapping.Apply(b.Count - place);
                    return mapping.Apply(s.InitializingFirst >= 0 ? s.ParticleNumber(i) : place);
                }
                case Kind.ParticleNumberNormalized:
                {
                    int divisor = s.Definition.BehaviorVersion >= 12 ? Math.Max(b.Count - 1, 1) : Math.Max(b.Count, 1);
                    return mapping.Apply(i * (1f / divisor));
                }
                case Kind.ControlPointDistance: return mapping.Apply(Vector3.Distance(b.Vectors(Field.Position)[i], s.ControlPointRef(controlPoint).Position));
            }
            return 0f;
        }

        float ReadScalar(float value) => isAngle ? value * (180f / MathF.PI) : isInteger ? MathF.Truncate(value) : value;

        static float Component(Vector3 v, int c) => c == 0 ? v.X : c == 1 ? v.Y : v.Z;

        /// <summary>VRF RandomNumberProvider: constant per particle (seeded per input and system), or varying per call and block of four.</summary>
        float Random(ParticleSystem s, int i)
        {
            var st = s.State<Seed>(stateSlot, this);
            var random = s.Random;
            if (varying)
            {
                int block = i < 0 ? -1 : i >> 2;
                if (st.CallStamp != s.CallStamp || st.Block != block)
                {
                    st.CallStamp = s.CallStamp;
                    st.Block = block;
                    float draw = random.Next01();
                    float sign = signFlip ? random.Next01() : 1f;
                    st.Varying = Shape(draw, sign);
                }
                return st.Varying;
            }
            if (st.RestartGeneration != s.RestartGeneration) { st.RestartGeneration = s.RestartGeneration; st.Drawn = false; }
            if (!st.Drawn) { st.Drawn = true; st.Value = (int)(random.Next01() * int.MinValue); }
            int id = i < 0 ? 0 : s.ParticleId(i);
            float d = random.ForParticle(id, st.Value);
            float sg = signFlip ? random.ForParticle(id, st.Value + SignFlipOffset) : 1f;
            return Shape(d, sg);
        }

        float Shape(float draw, float sign)
        {
            if (biased) draw = AttributeMapping.BiasFromParameter(Math.Min(1f, draw), biasParameter, biasType);
            float value = PMath.Lerp(randomMin, randomMax, draw);
            value = randomMin > randomMax ? Math.Min(Math.Max(value, randomMax), randomMin) : Math.Min(Math.Max(value, randomMin), randomMax);
            return sign < 0.5f ? -value : value;
        }
    }

    /// <summary>
    /// CParticleTransformInput (VRF ControlPointTransformProvider): a control point's position and,
    /// with m_bUseOrientation, its rotation; at a particle's creation time it is interpolated
    /// within the step. A range picks a random written control point between two indices.
    /// </summary>
    public sealed class TransformInput
    {
        readonly bool identity, useOrientation, isRange;
        readonly int cp, rangeMax;
        readonly float endGrowthTime;
        public static readonly HashSet<string> Unsupported = new HashSet<string>();

        TransformInput(bool identity, int cp, bool useOrientation) { this.identity = identity; this.cp = cp; this.useOrientation = useOrientation; }
        public static TransformInput ControlPoint(int cp, bool useOrientation) => new TransformInput(false, cp, useOrientation);
        public static readonly TransformInput Identity = new TransformInput(true, 0, false);
        /// <summary>The default most functions use: control point 0 with its orientation.</summary>
        public static readonly TransformInput Cp0 = ControlPoint(0, true);

        public TransformInput(Kv kv)
        {
            string type = kv.Str("m_nType", "PT_TYPE_CONTROL_POINT");
            switch (type)
            {
                case "PT_TYPE_CONTROL_POINT":
                    cp = kv.Int("m_nControlPoint");
                    useOrientation = kv.Bool("m_bUseOrientation", true);
                    break;
                case "PT_TYPE_CONTROL_POINT_RANGE":
                    cp = kv.Int("m_nControlPoint");
                    useOrientation = kv.Bool("m_bUseOrientation", true);
                    rangeMax = kv.Int("m_nControlPointRangeMax");
                    endGrowthTime = kv.Float("m_flEndCPGrowthTime");
                    isRange = true;
                    break;
                case "PT_TYPE_INVALID": identity = true; break;
                default: identity = true; Unsupported.Add(type); break; // named values are never set by this game
            }
        }

        /// <summary>The control point it reads (the low end of a range).</summary>
        public int ControlPointIndex => cp;
        internal bool IsRange => isRange;

        int Pick(ParticleSystem s)
        {
            if (!isRange) return cp;
            int low = cp, high = Math.Max(cp, rangeMax);
            Span<int> candidates = stackalloc int[ParticleSystem.MaxControlPoints];
            int candCount = 0;
            for (int c = Math.Max(low, 0); c <= Math.Min(high, ParticleSystem.MaxControlPoints - 1); c++)
                if (s.IsControlPointSet(c)) candidates[candCount++] = c;
            float growth = endGrowthTime == 0f ? 1f : Math.Min(s.Age, endGrowthTime) / endGrowthTime;
            if (growth < 1f)
            {
                float limit = MathF.Floor(Math.Clamp(growth, 0f, 1f) * (high - low) + low);
                int candidate = low + s.Random.NextIndex((int)limit - low + 1);
                for (int k = 0; k < candCount; k++)
                    if (candidates[k] == candidate) return candidate;
            }
            else if (candCount == 0) return cp;
            int index = s.Random.NextIndex(candCount);
            return candCount == 0 ? cp : candidates[Math.Min(index, candCount - 1)];
        }

        public Matrix4x4 Next(ParticleSystem s)
        {
            if (identity) return Matrix4x4.Identity;
            ref readonly var p = ref s.ControlPointRef(Pick(s));
            var m = useOrientation ? p.Rotation : Matrix4x4.Identity;
            m.Translation = p.Position;
            return m;
        }

        public Matrix4x4 AtTime(ParticleSystem s, float time)
        {
            if (identity) return Matrix4x4.Identity;
            int c = Pick(s);
            float k = s.StepFraction(time);
            ref readonly var cur = ref s.ControlPointRef(c);
            if (k >= 1f)
            {
                var m = useOrientation ? cur.Rotation : Matrix4x4.Identity;
                m.Translation = cur.Position;
                return m;
            }
            ref readonly var prev = ref s.PreviousControlPointRef(c);
            Matrix4x4 mat;
            if (!useOrientation) mat = Matrix4x4.Identity;
            else if (prev.Forward == cur.Forward && prev.Left == cur.Left && prev.Up == cur.Up) mat = cur.Rotation;
            else mat = Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(
                Quaternion.CreateFromRotationMatrix(prev.Rotation),
                Quaternion.CreateFromRotationMatrix(cur.Rotation), k));
            mat.Translation = Vector3.Lerp(prev.Position, cur.Position, k);
            return mat;
        }

        public Vector3 PositionAtTime(ParticleSystem s, float time)
        {
            if (identity) return Vector3.Zero;
            int c = Pick(s);
            float k = s.StepFraction(time);
            ref readonly var cur = ref s.ControlPointRef(c);
            return k >= 1f ? cur.Position : Vector3.Lerp(s.PreviousControlPointRef(c).Position, cur.Position, k);
        }
    }

    /// <summary>CParticleVectorInput, ported from VRF IVectorProvider.</summary>
    public sealed class VectorInput
    {
        enum Kind { Literal, ParticleVector, ParticleInitialVector, ParticleVelocity, CpValue, CpDelta, CpRelativePosition, CpRelativeDir, FloatComponents, FloatInterp, Random, RandomOffset, CpRelativeRandomDir }

        readonly Kind kind;
        readonly Vector3 literal, cpScale = Vector3.One, relative, randomMin, randomMax, attributeScale = Vector3.One, out0, out1 = Vector3.One;
        readonly int cp, deltaCp;
        readonly int stateSlot = -1;
        readonly Field attribute = Field.Color;
        readonly FloatInput x, y, z, interp;
        readonly float interpIn0, interpIn1 = 1f;
        readonly bool clamped, degenerate, isVector;
        /// <summary>True when evaluating this input can vary across particles in a single step.</summary>
        public readonly bool IsPerParticle;
        readonly (float position, Vector3 color)[] gradient;
        sealed class RandomState : IReusableState
        {
            public long CallStamp = -1;
            public int Block = int.MinValue;
            public readonly float[] Draws = new float[12];
            public void Reset() { CallStamp = -1; Block = int.MinValue; Array.Clear(Draws, 0, Draws.Length); }
        }
        readonly TransformInput cpTransform;
        public static readonly HashSet<string> Unsupported = new HashSet<string>();

        VectorInput(Vector3 value) { kind = Kind.Literal; literal = value; }
        VectorInput(int controlPoint) { kind = Kind.CpValue; cp = controlPoint; cpScale = Vector3.One; }
        public static VectorInput Literal(Vector3 value) => new VectorInput(value);
        public static VectorInput ControlPointValue(int controlPoint) => new VectorInput(controlPoint);
        public bool IsLiteral => kind == Kind.Literal;

        public VectorInput(Kv kv)
        {
            string type = kv.Str("m_nType", "PVEC_TYPE_LITERAL");
            switch (type)
            {
                case "PVEC_TYPE_LITERAL": kind = Kind.Literal; literal = kv.Vec("m_vLiteralValue"); break;
                case "PVEC_TYPE_LITERAL_COLOR": kind = Kind.Literal; literal = kv.Vec("m_LiteralColor") / 255f; break;
                case "PVEC_TYPE_PARTICLE_VECTOR":
                case "PVEC_TYPE_PARTICLE_INITIAL_VECTOR":
                    kind = type == "PVEC_TYPE_PARTICLE_VECTOR" ? Kind.ParticleVector : Kind.ParticleInitialVector;
                    attribute = kv.Field("m_nVectorAttribute", Field.Color);
                    isVector = Fields.IsVector(attribute);
                    IsPerParticle = true;
                    if (kind == Kind.ParticleInitialVector) ParticleSystemDefinition.RecordInitialField(attribute);
                    attributeScale = kv.Vec("m_vVectorAttributeScale", Vector3.One);
                    break;
                case "PVEC_TYPE_PARTICLE_VELOCITY": kind = Kind.ParticleVelocity; IsPerParticle = true; attributeScale = kv.Vec("m_vVectorAttributeScale", Vector3.One); break;
                case "PVEC_TYPE_CP_VALUE": kind = Kind.CpValue; cp = kv.Int("m_nControlPoint"); cpScale = kv.Vec("m_vCPValueScale", Vector3.One); break;
                case "PVEC_TYPE_CP_DELTA": kind = Kind.CpDelta; cp = kv.Int("m_nControlPoint"); deltaCp = kv.Int("m_nDeltaControlPoint"); break;
                case "PVEC_TYPE_CP_RELATIVE_POSITION": kind = Kind.CpRelativePosition; cp = kv.Int("m_nControlPoint"); relative = kv.Vec("m_vCPRelativePosition"); break;
                case "PVEC_TYPE_CP_RELATIVE_DIR": kind = Kind.CpRelativeDir; cp = kv.Int("m_nControlPoint"); relative = kv.Vec("m_vCPRelativeDir", Vector3.UnitX); break;
                case "PVEC_TYPE_FLOAT_COMPONENTS":
                    kind = Kind.FloatComponents;
                    x = kv.FloatInput("m_FloatComponentX", 0f);
                    y = kv.FloatInput("m_FloatComponentY", 0f);
                    z = kv.FloatInput("m_FloatComponentZ", 0f);
                    IsPerParticle = x.IsPerParticle || y.IsPerParticle || z.IsPerParticle;
                    break;
                case "PVEC_TYPE_FLOAT_INTERP_CLAMPED":
                case "PVEC_TYPE_FLOAT_INTERP_OPEN":
                case "PVEC_TYPE_FLOAT_INTERP_GRADIENT":
                    kind = Kind.FloatInterp;
                    clamped = type == "PVEC_TYPE_FLOAT_INTERP_CLAMPED";
                    interp = kv.FloatInput("m_FloatInterp", 0f);
                    IsPerParticle = interp.IsPerParticle;
                    interpIn0 = kv.Float("m_flInterpInput0");
                    interpIn1 = kv.Float("m_flInterpInput1", 1f);
                    out0 = kv.Vec("m_vInterpOutput0");
                    out1 = kv.Vec("m_vInterpOutput1", Vector3.One);
                    if (type == "PVEC_TYPE_FLOAT_INTERP_GRADIENT") gradient = ReadGradient(kv.Sub("m_Gradient"));
                    break;
                case "PVEC_TYPE_RANDOM_UNIFORM":
                case "PVEC_TYPE_RANDOM_UNIFORM_OFFSET":
                case "PVEC_TYPE_CP_RELATIVE_RANDOM_DIR":
                    kind = type == "PVEC_TYPE_RANDOM_UNIFORM" ? Kind.Random : type == "PVEC_TYPE_RANDOM_UNIFORM_OFFSET" ? Kind.RandomOffset : Kind.CpRelativeRandomDir;
                    randomMin = kv.Vec("m_vRandomMin");
                    randomMax = kv.Vec("m_vRandomMax");
                    degenerate = Vector3.DistanceSquared(randomMin, randomMax) <= PMath.FloatEpsilon;
                    if (!degenerate) stateSlot = ParticleSystemDefinition.AllocStateSlot();
                    IsPerParticle = !degenerate || kind != Kind.Random;
                    attribute = kv.Field("m_nVectorAttribute", Field.Color);
                    isVector = Fields.IsVector(attribute);
                    attributeScale = kv.Vec("m_vVectorAttributeScale", Vector3.One);
                    cp = kv.Int("m_nControlPoint");
                    cpTransform = TransformInput.ControlPoint(cp, true);
                    break;
                default: kind = Kind.Literal; literal = kv.Vec("m_vLiteralValue"); Unsupported.Add(type); break;
            }
        }

        public Vector3 Eval(ParticleSystem s, int i = -1)
        {
            switch (kind)
            {
                case Kind.CpValue: return s.ControlPointRef(cp).Position * cpScale;
                case Kind.CpDelta: return s.ControlPointRef(cp).Position - s.ControlPointRef(deltaCp).Position;
                case Kind.CpRelativePosition: return Vector3.Transform(relative, s.ControlPointRef(cp).Transform);
                case Kind.CpRelativeDir: return Vector3.TransformNormal(relative, s.ControlPointRef(cp).Rotation);
                case Kind.FloatComponents: return new Vector3(x.Eval(s, i), y.Eval(s, i), z.Eval(s, i));
                case Kind.FloatInterp:
                {
                    float span = interpIn1 - interpIn0;
                    float t = span != 0f ? (interp.Eval(s, i) - interpIn0) / span : 0f;
                    if (gradient != null) return EvalGradient(gradient, t);
                    if (clamped) t = PMath.Saturate(t);
                    return Vector3.Lerp(out0, out1, t);
                }
                case Kind.Random:
                case Kind.RandomOffset:
                case Kind.CpRelativeRandomDir:
                {
                    var v = RandomDraw(s, i);
                    if (kind == Kind.RandomOffset)
                    {
                        var b = s.Particles;
                        var attr = i >= 0 && isVector ? b.Vectors(attribute)[i]
                            : b.Count > 0 && isVector ? b.Vectors(attribute)[0] : Vector3.Zero;
                        v = attributeScale * attr + v;
                    }
                    else if (kind == Kind.CpRelativeRandomDir)
                        v = Vector3.TransformNormal(v, i >= 0 ? cpTransform.AtTime(s, s.Particles.Floats(Field.CreationTime)[i]) : cpTransform.Next(s));
                    return v;
                }
                case Kind.ParticleVector:
                case Kind.ParticleInitialVector:
                    if (i < 0 || !isVector) return Vector3.Zero;
                    return attributeScale * (kind == Kind.ParticleVector || s.InitializingFirst >= 0
                        ? s.Particles.Vectors(attribute)[i] : s.Particles.InitialVectors(attribute)[i]);
                case Kind.ParticleVelocity:
                    if (i < 0 || s.FrameTime <= 0f) return Vector3.Zero;
                    return attributeScale * ((s.Particles.Vectors(Field.Position)[i] - s.Particles.Vectors(Field.PositionPrevious)[i]) / s.FrameTime);
                default: return literal;
            }
        }

        /// <summary>VRF RandomUniformVectorProvider: one draw per block of four particles and per function call.</summary>
        Vector3 RandomDraw(ParticleSystem s, int i)
        {
            if (degenerate) return randomMin;
            var st = s.State<RandomState>(stateSlot, this);
            int block = i < 0 ? -1 : i >> 2;
            if (st.CallStamp != s.CallStamp || st.Block != block)
            {
                // VRF reserves 12 draws per block; lane k takes draws k, k + 4 and k + 8.
                st.CallStamp = s.CallStamp;
                st.Block = block;
                for (int k = 0; k < 12; k++) st.Draws[k] = s.Random.Next01();
            }
            int lane = i < 0 ? 0 : i & 3;
            var d = new Vector3(st.Draws[lane], st.Draws[lane + 4], st.Draws[lane + 8]);
            return randomMin + (randomMax - randomMin) * d;
        }

        static (float, Vector3)[] ReadGradient(Kv kv)
        {
            // VRF ColorGradient: stops clamped to [0, 1], sorted by position, colors in bytes.
            return kv.List("m_Stops")
                .Select(o => new Kv(o as Dictionary<string, object>))
                .Select(stop => (Math.Clamp(stop.Float("m_flPosition"), 0f, 1f), stop.Vec("m_Color")))
                .OrderBy(stop => stop.Item1)
                .ToArray();
        }

        static Vector3 EvalGradient((float position, Vector3 color)[] g, float t)
        {
            if (g.Length == 0) return Vector3.One;
            int low = 0, high = g.Length - 1, index = -1;
            while (low <= high)
            {
                int middle = (low + high) >> 1;
                if (t > g[middle].position) low = middle + 1;
                else if (g[middle].position > t) high = middle - 1;
                else { index = middle; break; }
            }
            if (index == -1) index = high;
            if (index < 0) return g[0].color / 255f;
            if (index == g.Length - 1) return g[index].color / 255f;
            float span = g[index + 1].position - g[index].position;
            if (span < 1e-5f) return g[index].color / 255f;
            var blended = Vector3.Lerp(g[index].color, g[index + 1].color, (t - g[index].position) / span);
            return new Vector3(MathF.Truncate(blended.X), MathF.Truncate(blended.Y), MathF.Truncate(blended.Z)) / 255f;
        }
    }
}
