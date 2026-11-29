using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public partial class ParticleSystemTests
    {
        const float Dt = 1f / 60f;

        // Created by ChatGPT/Codex: actual old lightning sources use CP-relative spheres and offsets.
        [Test]
        public void LegacySphere_UsesControlPointScaleAndLocalConvention_WithLegacyOffset()
        {
            var s = Make(@"m_nBehaviorVersion = 12 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphere"" m_nControlPointNumber = 2 m_nScaleCP = 3
                    m_fRadiusMin = 10 m_fRadiusMax = 10 m_vecDistanceBias = [1,0,0] m_bLocalCoords = true
                    m_LocalCoordinateSystemSpeedMin = [0,10,0] m_LocalCoordinateSystemSpeedMax = [0,10,0] }
                    { _class = ""C_INIT_PositionOffset"" m_nControlPointNumber = 2 m_bLocalCoords = true
                      m_OffsetMin = [10,0,0] m_OffsetMax = [10,0,0] } ]");
            s.SetControlPoint(2, ControlPoint.At(new Vector3(100f, 200f, 0f)));
            s.SetControlPointOrientation(2, Vector3.UnitY, -Vector3.UnitX, Vector3.UnitZ);
            s.SetControlPoint(3, ControlPoint.At(new Vector3(2f, 3f, 4f)));
            s.Step(Dt);
            Assert.IsEmpty(s.Definition.Unsupported);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                var p = s.Particles.Vectors(Field.Position)[i];
                var v = (p - s.Particles.Vectors(Field.PositionPrevious)[i]) / 0.05f;
                Assert.AreEqual(100f, p.X, 0.01f);
                Assert.AreEqual(20f, System.Math.Abs(p.Y - 210f), 0.01f);
                Assert.AreEqual(40f, v.X, 0.01f);
                Assert.AreEqual(0f, v.Y, 0.01f);
            }
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void OscillateVector_OffsetsPositionAndPreviousWithoutAddingVelocity()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantLifespan = 10
                m_Operators = [ { _class = ""C_OP_OscillateVector"" m_RateMin = [3, 0, 0] m_RateMax = [3, 0, 0]
                    m_flOscMult = 0 m_flOscAdd = 0.5 m_bOffset = true } ]");
            s.Step(0.1f);
            Assert.AreEqual(0.3f, s.Particles.Vectors(Field.Position)[0].X, 0.001f);
            Assert.AreEqual(s.Particles.Vectors(Field.Position)[0], s.Particles.Vectors(Field.PositionPrevious)[0]);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void NormalLock_RotatesNormalsWithTheControlPoint()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantLifespan = 10
                m_Operators = [ { _class = ""C_OP_NormalLock"" } ]");
            s.Step(Dt);
            s.Particles.Vectors(Field.Normal)[0] = Vector3.UnitX;
            s.SetControlPointOrientation(0, Vector3.UnitY, -Vector3.UnitX, Vector3.UnitZ);
            s.Step(Dt);
            Assert.That(Vector3.Distance(Vector3.UnitY, s.Particles.Vectors(Field.Normal)[0]), Is.LessThan(0.001f));
        }

        // Created by ChatGPT/Codex: route particles follow authored CP endpoints in both path versions.
        [TestCase(7, "C_INIT_CreateSequentialPath", "C_OP_LockToSavedSequentialPath")]
        [TestCase(8, "C_INIT_CreateSequentialPathV2", "C_OP_LockToSavedSequentialPathV2")]
        public void GodspeedPath_SavesEndpointsAndFollowsTheirMovement(int version, string create, string follow)
        {
            var s = Make("m_nBehaviorVersion = " + version + @" m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [ { _class = """ + create + @""" m_flNumToAssign = 3 m_bSaveOffset = true
                    m_PathParams = { m_nStartControlPointNumber = 0 m_nEndControlPointNumber = 2 } } ]
                m_Operators = [ { _class = """ + follow + @""" m_PathParams = { m_nStartControlPointNumber = 0 m_nEndControlPointNumber = 2 } } ]");
            s.SetControlPoint(2, ControlPoint.At(Vector3.UnitX * 100f)); s.Step(Dt);
            Assert.AreEqual(50f, s.Particles.Vectors(Field.Position)[1].X, 0.01f);
            Assert.AreEqual(100f, s.Particles.Vectors(Field.Position)[2].X, 0.01f);
            s.SetControlPoint(2, ControlPoint.At(Vector3.UnitX * 200f)); s.Step(Dt);
            Assert.AreEqual(100f, s.Particles.Vectors(Field.Position)[1].X, 0.01f);
            Assert.AreEqual(200f, s.Particles.Vectors(Field.Position)[2].X, 0.01f);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void RouteWarning_MeasuresItsEndpoints_AndPlacesPointListInOrder()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_PreEmissionOperators = [ { _class = ""C_OP_DistanceBetweenCPsToCP"" m_nEndCP = 2 m_nOutputCP = 3 m_flInputMax = 1000 } ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [ { _class = ""C_INIT_PointList"" m_bPlaceAlongPath = true m_nNumPointsAlongPath = 3
                    m_pointList = [ { m_nControlPoint = 0 } { m_nControlPoint = 2 } ] } ]");
            s.SetControlPoint(2, ControlPoint.At(Vector3.UnitX * 500f)); s.Step(Dt);
            Assert.AreEqual(0.5f, s.ControlPoint(3).Position.X, 0.001f);
            Assert.AreEqual(250f, s.Particles.Vectors(Field.Position)[1].X, 0.001f);
            Assert.AreEqual(500f, s.Particles.Vectors(Field.Position)[2].X, 0.001f);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void ChargeEndCap_FadesFromTheLiveValue_AndNoiseEmitterStopsAtItsDuration()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_NoiseEmitter"" m_flOutputMin = 10 m_flOutputMax = 10 m_flEmissionDuration = 0.2 } ]
                m_Operators = [ { _class = ""C_OP_LerpEndCapScalar"" m_nFieldOutput = 7 m_flOutput = 0 m_flLerpTime = 0.2 } ]");
            Run(s, 0.4f);
            Assert.That(s.Particles.Count, Is.InRange(2, 3)); // Source floors its floating emission budget.
            s.Particles.Floats(Field.Alpha)[0] = 0.6f;
            s.EndCap(); s.Step(Dt); Run(s, 0.1f);
            Assert.AreEqual(0.3f, s.Particles.Floats(Field.Alpha)[0], 0.02f);
            Run(s, 0.2f); Assert.AreEqual(0f, s.Particles.Floats(Field.Alpha)[0], 0.001f);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void DistanceRemap_RampsOnTheSimulationClock()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantLifespan = 10 m_flConstantRadius = 5
                m_Initializers = [ { _class = ""C_INIT_PointList"" m_pointList = [ { m_vOffset = [100, 0, 0] } ] } ]
                m_Operators = [ { _class = ""C_OP_DistanceToTransform"" m_flInputMax = 100 m_nSetMethod = ""PARTICLE_SET_RAMP_CURRENT_VALUE"" } ]");
            s.Step(0.1f);
            Assert.AreEqual(5.1f, s.Particles.Floats(Field.Radius)[0], 0.001f);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void DirectionRemap_RotatesNormalizesAndBlendsWithClampedParticleStrength()
        {
            var s = Make(@"m_nInitialParticles = 3 m_flConstantLifespan = 10
                m_Operators = [ { _class = ""C_OP_RemapDirectionToCPToVector"" m_nCP = 3 m_nFieldOutput = 21
                    m_bNormalize = true m_flScale = 2 m_nFieldStrength = 18 m_vecOffsetAxis = [0, 0, 1] m_flOffsetRot = 90 m_flOpStrength = 0.5 } ]");
            s.Step(Dt);
            s.SetControlPoint(3, ControlPoint.At(new Vector3(10f, 20f, 0f)));
            var pos = s.Particles.Vectors(Field.Position); var normals = s.Particles.Vectors(Field.Normal);
            var strengths = s.Particles.Floats(Field.ScratchFloat);
            pos[0] = pos[2] = new Vector3(13f, 24f, 0f); pos[1] = new Vector3(10f, 20f, 0f);
            for (int i = 0; i < 3; i++) normals[i] = Vector3.UnitZ * 2f;
            strengths[0] = 0.25f; strengths[1] = 2f; strengths[2] = -1f;
            s.Step(Dt);
            Assert.Less(Vector3.Distance(new Vector3(-0.4f, 0.3f, 1.5f), normals[0]), 0.001f);
            Assert.AreEqual(Vector3.Zero, normals[1]);
            Assert.AreEqual(Vector3.UnitZ * 2f, normals[2]);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void DirectionRemap_UnnormalizedUsesThePreviousStepForItsRate()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantLifespan = 10
                m_Operators = [ { _class = ""C_OP_RemapDirectionToCPToVector"" m_nFieldOutput = 21 m_flScale = 2 } ]");
            s.Step(0.1f); s.Particles.Vectors(Field.Position)[0] = Vector3.UnitX * 3f;
            s.Step(0.05f);
            Assert.AreEqual(Vector3.UnitX * 60f, s.Particles.Vectors(Field.Normal)[0]);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void OriginalAftershock_ShockwaveHasSupportedRadialNormals()
        {
            const string path = "particles/valve/earthshaker/earthshaker_arcana/earthshaker_arcana_aftershock_v2_shockwave.vpcf";
            var def = new ParticleSystemDefinition(path, System.IO.File.ReadAllText("Assets/Art/Vfx/Resources/vfx/" + path + ".txt"), null);
            Assert.IsEmpty(def.Unsupported);
            var s = new ParticleSystem(def, 7);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 200f, 0f)));
            s.SetControlPoint(3, ControlPoint.At(new Vector3(100f, 200f, 0f)));
            s.SetControlPoint(1, ControlPoint.At(Vector3.One * 300f));
            s.Step(Dt); Assert.Greater(s.Particles.Count, 0);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                var delta = s.Particles.Vectors(Field.Position)[i] - s.ControlPoint(3).Position;
                var expected = delta.LengthSquared() == 0f ? Vector3.Zero : Vector3.Normalize(delta);
                Assert.Less(Vector3.Distance(expected, s.Particles.Vectors(Field.Normal)[i]), 0.001f);
            }
        }

        static ParticleSystem Make(string body, int seed = 1) =>
            new ParticleSystem(new ParticleSystemDefinition("test.vpcf", "{ _class = \"CParticleSystemDefinition\" " + body + " }", null), seed);

        static void Run(ParticleSystem s, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) s.Step(Dt);
        }

        [Test]
        public void InstantaneousEmitter_EmitsAtStartTime_DecayKillsAfterLifespan()
        {
            var s = Make(@"m_flConstantLifespan = 0.5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 5 m_flStartTime = 0.2 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]");

            Run(s, 0.1f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Run(s, 0.2f);
            Assert.That(s.Particles.Count, Is.EqualTo(5));
            Run(s, 0.6f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(s.IsFinished, Is.True);
        }

        [Test]
        public void ContinuousEmitter_EmitsAtRate()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 30 } ]");
            Run(s, 1f);
            Assert.That(s.Particles.Count, Is.InRange(29, 31));
        }

        [Test]
        public void PositionLock_ParticlesFollowControlPoint()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_PositionLock"" } ]");
            s.Step(Dt);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 0f)));
            s.Step(Dt);
            Assert.That(s.Particles.Vectors(Field.Position)[0].X, Is.EqualTo(100f).Within(0.01f));
        }

        [Test]
        public void FloatInput_RemapsControlPointComponent()
        {
            var s = Make(@"m_Initializers = [ { _class = ""C_INIT_InitFloat"" m_InputValue = {
                    m_nType = ""PF_TYPE_CONTROL_POINT_COMPONENT"" m_nControlPoint = 2 m_nVectorComponent = 1
                    m_nMapType = ""PF_MAP_TYPE_REMAP"" m_flInput0 = 0.0 m_flInput1 = 10.0 m_flOutput0 = 100.0 m_flOutput1 = 200.0 } } ]
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]");
            s.SetControlPoint(2, ControlPoint.At(new Vector3(0f, 5f, 0f)));
            s.Step(Dt);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(150f).Within(0.01f));
        }

        [Test]
        public void ColorInterpolate_ReachesFadeColorAtEnd()
        {
            var s = Make(@"m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_ColorInterpolate"" m_ColorFade = [ 0, 0, 0 ] m_flFadeEndTime = 0.5 } ]");
            Run(s, 0.6f);
            Assert.That(s.Particles.Vectors(Field.Color)[0].X, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void Noise_StaysInRangeAndVaries()
        {
            float lo = 1f, hi = -1f;
            for (int k = 0; k < 500; k++)
            {
                float n = Noise.Value3D(new Vector3(k * 0.37f, k * 0.11f, k * 0.53f));
                lo = System.Math.Min(lo, n);
                hi = System.Math.Max(hi, n);
            }
            Assert.That(lo, Is.GreaterThanOrEqualTo(-1f));
            Assert.That(hi, Is.LessThanOrEqualTo(1f));
            Assert.That(hi - lo, Is.GreaterThan(0.5f));
        }

        [Test]
        public void InitialVelocityNoise_VelocityWithinOutputRange()
        {
            // Behavior version 12: below 6 the noise would be skipped, the sphere having written the previous position first.
            var s = Make(@"m_nBehaviorVersion = 12 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 20 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" m_fRadiusMax = 200 }
                    { _class = ""C_INIT_InitialVelocityNoise"" m_vecOutputMin = [ -50, -50, 100 ] m_vecOutputMax = [ 50, 50, 200 ] } ]");
            s.Step(Dt);
            var pos = s.Particles.Vectors(Field.Position);
            var prev = s.Particles.Vectors(Field.PositionPrevious);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                // Velocities on the first frame are steps over VRF's first-frame step (0.05 s).
                var v = (pos[i] - prev[i]) / 0.05f;
                Assert.That(v.X, Is.InRange(-50.01f, 50.01f));
                Assert.That(v.Z, Is.InRange(99.99f, 200.01f));
            }
        }

        [Test]
        public void InitRemapParticleCountToScalar_CountsSpawnsAcrossFrames()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 60 } ]
                m_Initializers = [ { _class = ""C_INIT_RemapParticleCountToScalar"" m_nInputMax = 4 m_flOutputMin = 10 m_flOutputMax = 50 } ]");
            Run(s, 0.2f);
            var r = s.Particles.Floats(Field.Radius);
            Assert.That(r[0], Is.EqualTo(10f).Within(0.01f));
            Assert.That(r[2], Is.EqualTo(30f).Within(0.01f));
            Assert.That(r[6], Is.EqualTo(50f).Within(0.01f));
        }

        [Test]
        public void FadeAndKill_FadesOutThenKills()
        {
            var s = Make(@"m_flConstantLifespan = 1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_FadeAndKill"" m_flEndFadeInTime = 0 m_flStartFadeOutTime = 0.5 } ]");
            Run(s, 0.25f);
            Assert.That(s.Particles.Floats(Field.Alpha)[0], Is.EqualTo(1f).Within(0.01f));
            Run(s, 0.5f);
            Assert.That(s.Particles.Floats(Field.Alpha)[0], Is.EqualTo(0.5f).Within(0.06f));
            Run(s, 0.3f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
        }

        [Test]
        public void RampScalarLinearSimple_RampsOnlyInsideWindow()
        {
            var s = Make(@"m_flConstantLifespan = 1 m_flConstantRadius = 0
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_RampScalarLinearSimple"" m_Rate = 100 m_flEndTime = 0.5 } ]");
            Run(s, 0.9f);
            Assert.That(s.Particles.Floats(Field.Radius)[0], Is.EqualTo(50f).Within(2f));
        }

        [Test]
        public void RenderTrails_StretchesBackAlongMotion()
        {
            // Moving +X at 600 u/s; trail length 0.1 s в†’ 60 units behind the head, width 2 Г— radius 5.
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" m_LocalCoordinateSystemSpeedMin = [ 600, 0, 0 ] m_LocalCoordinateSystemSpeedMax = [ 600, 0, 0 ] } ]
                m_Operators = [ { _class = ""C_OP_BasicMovement"" } ]
                m_Renderers = [ { _class = ""C_OP_RenderTrails"" m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            Run(s, 0.5f);
            var trail = (RenderTrails)s.Definition.Renderers[0];
            var records = new System.Collections.Generic.List<TrailInstance>();
            trail.Fill(s, Context(new Vector3(0f, 0f, 1000f)), records);
            Assert.That(records.Count, Is.EqualTo(1));
            var t = records[0];
            var along = new Vector3(t.AxisV.X, t.AxisV.Y, t.AxisV.Z);
            Assert.That(along.Length() * 2f, Is.EqualTo(60f).Within(0.5f));
            Assert.That(along.X, Is.LessThan(0f)); // runs back from the head
            Assert.That(t.CenterTailAlpha.X, Is.EqualTo(s.Particles.Vectors(Field.Position)[0].X - 30f).Within(0.5f));
            Assert.That(t.AxisU.W, Is.EqualTo(5f).Within(0.01f)); // head half width = radius
        }

        [Test]
        public void RenderRopes_PassesThroughParticlesWithWorldV()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_flTextureVWorldSize = 50 m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex"" } ] } ]");
            s.Step(Dt);
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < 3; i++) pos[i] = new Vector3(i * 100f, 0f, 0f);
            var rope = (RenderRopes)s.Definition.Renderers[0];
            var records = new System.Collections.Generic.List<RopeVertex>();
            var ctx = Context(new Vector3(100f, 0f, 1000f));
            rope.Fill(s, ctx, records);
            // Screen coverage 200 * 1 / 1000 в†’ sqrt * 1024 / 3 nodes * 0.1 = 15 subdivisions в†’ 16 per segment.
            Assert.That(records.Count / 4, Is.EqualTo(32));
            // The last quad ends on the last particle; V is the raw arc length, mapped by 1 / 50 in the shader.
            var end = (records[records.Count - 3].Position + records[records.Count - 2].Position) / 2f;
            Assert.That(end.X, Is.EqualTo(200f).Within(0.01f));
            Assert.That(records[records.Count - 2].CornerV.Z, Is.EqualTo(200f).Within(0.01f));
            var u = new SpritecardUniforms();
            rope.Uniforms(s, ctx, u);
            Assert.That(u.uRopeVMapping.Y, Is.EqualTo(1f / 50f).Within(1e-6f));
        }

        [Test]
        public void TextureControls_RotationInRadiansWithoutSheet()
        {
            var s = Make(@"m_Renderers = [ { _class = ""C_OP_RenderRopes"" m_flRadiusScale = 1.5 m_vecTexturesInput = [ { m_hTexture = ""materials/t.vtex""
                m_TextureControls = { m_flFinalTextureUVRotation = 90.0 m_flFinalTextureScaleU = 2.0 } } ] } ]");
            var r = (SpriteCard)s.Definition.Renderers[0];
            var u = new SpritecardUniforms();
            r.Uniforms(s, Context(Vector3.Zero), u);
            Assert.That(u.uLayerUvRotation[0], Is.EqualTo(System.MathF.PI / 2f).Within(1e-5f));
            Assert.That(u.uLayerUvScaleOffset[0].X, Is.EqualTo(2f));
            Assert.That(r.RadiusScale.Eval(s), Is.EqualTo(1.5f));
        }

        static RenderContext Context(Vector3 camera) => new RenderContext
        {
            Camera = new RenderView
            {
                Location = camera, Forward = Vector3.Normalize(-camera == Vector3.Zero ? -Vector3.UnitZ : -camera),
                Right = Vector3.UnitX, Up = Vector3.UnitY, ProjectionM22 = 1f, WindowSize = new Vector2(1920f, 1080f),
            },
        };

        [Test]
        public void BehaviorVersionBelow6_FirstWriterWins()
        {
            const string body = @"m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_InitFloat"" m_InputValue = 10 }
                    { _class = ""C_INIT_InitFloat"" m_InputValue = 20 } ]";
            var old = Make("m_nBehaviorVersion = 5 " + body);
            old.Step(Dt);
            Assert.That(old.Particles.Floats(Field.Radius)[0], Is.EqualTo(10f));
            var current = Make("m_nBehaviorVersion = 12 " + body);
            current.Step(Dt);
            Assert.That(current.Particles.Floats(Field.Radius)[0], Is.EqualTo(20f));
        }

        [Test]
        public void ContinuousEmitter_SpreadsCreationTimesOverTheStep()
        {
            var s = Make(@"m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_ContinuousEmitter"" m_flEmitRate = 600 } ]");
            s.Step(Dt);
            s.Step(Dt);
            var created = s.Particles.Floats(Field.CreationTime);
            Assert.That(s.Particles.Count, Is.InRange(19, 21));
            Assert.That(created[s.Particles.Count - 1] - created[0], Is.GreaterThan(Dt * 0.8f));
        }

        [Test]
        public void KilledParentParticles_EmitInChild()
        {
            var child = new ParticleSystemDefinition("child.vpcf", @"{ _class = ""CParticleSystemDefinition"" m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 2 m_flInitFromKilledParentParticles = 1.0 } ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", @"{ _class = ""CParticleSystemDefinition"" m_flConstantLifespan = 0.1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Children = [ { m_ChildRef = ""child.vpcf"" } ] }", path => child);
            var s = new ParticleSystem(parent, 1);
            Run(s, 0.3f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(s.Children[0].Particles.Count, Is.EqualTo(6));
        }

        [Test]
        public void CreateFromParentParticles_WalksParentsAndUnbindsWhenTheyDie()
        {
            var child = new ParticleSystemDefinition("child.vpcf", @"{ m_nBehaviorVersion = 12 m_flConstantLifespan = 10
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 4 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateFromParentParticles"" } ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", @"{ m_flConstantLifespan = 0.1
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 3 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_Decay"" } ]
                m_Children = [ { m_ChildRef = ""child.vpcf"" } ] }", p => child);
            var s = new ParticleSystem(parent, 1);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 0f)));
            s.Step(Dt);

            var c = s.Children[0];
            Assert.That(c.Particles.Count, Is.EqualTo(4));
            var indices = c.Particles.Floats(Field.ParentParticleIndex);
            Assert.That(new[] { indices[0], indices[1], indices[2], indices[3] }, Is.EqualTo(new[] { 0f, 1f, 2f, 0f }));
            Assert.That(c.Particles.Floats(Field.ParentParticleId)[3], Is.EqualTo((float)s.ParticleId(0)));
            Assert.That(c.Particles.Vectors(Field.Position)[1].X, Is.EqualTo(100f).Within(0.01f));

            Run(s, 0.3f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(c.Particles.Floats(Field.ParentParticleId)[0], Is.EqualTo((float)int.MinValue));
        }

        // Created by ChatGPT/Codex: V2 glows stay bound to debris as its buffer compacts.
        static ParticleSystem ParentInheritanceTree(string operators, int children = 4, int parents = 3)
        {
            var child = new ParticleSystemDefinition("child.vpcf", "{ m_nBehaviorVersion = 9 m_flConstantLifespan = 10 " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = " + children + " } ] " +
                "m_Operators = [ " + operators + " ] }", null);
            var parent = new ParticleSystemDefinition("parent.vpcf", "{ m_nBehaviorVersion = 9 m_flConstantLifespan = 10 " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = " + parents + " } ] " +
                "m_Operators = [ { _class = \"C_OP_Decay\" } ] m_Children = [ { m_ChildRef = \"child.vpcf\" } ] }", p => child);
            var s = new ParticleSystem(parent, 42);
            s.Step(Dt);
            return s;
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void InheritParentV2_KeepsPositionAndSizeBindingAfterParentCompaction()
        {
            var s = ParentInheritanceTree(@"{ _class = ""C_OP_InheritFromParentParticlesV2"" m_flScale = 5 }
                { _class = ""C_OP_InheritFromParentParticlesV2"" m_nFieldOutput = 0 }");
            var c = s.Children[0];
            for (int i = 0; i < 3; i++)
            {
                s.Particles.Vectors(Field.Position)[i] = Vector3.UnitX * (i + 1) * 10f;
                s.Particles.Floats(Field.Radius)[i] = (i + 1) * 2f;
            }
            s.Step(Dt);
            Assert.AreEqual(20f, c.Particles.Floats(Field.Radius)[1], 0.001f);
            Assert.AreEqual(20f, c.Particles.Vectors(Field.Position)[1].X, 0.001f);
            s.Particles.Kill(0); s.Step(Dt);
            s.Particles.Vectors(Field.Position)[0] = Vector3.UnitX * 200f;
            s.Particles.Floats(Field.Radius)[0] = 40f;
            s.Step(Dt);
            Assert.AreEqual(10f, c.Particles.Vectors(Field.Position)[0].X, 0.001f, "A missing parent leaves the last inherited value.");
            Assert.AreEqual(200f, c.Particles.Vectors(Field.Position)[1].X, 0.001f);
            Assert.AreEqual(200f, c.Particles.Floats(Field.Radius)[1], 0.001f);
            Assert.AreEqual(0f, c.Particles.Floats(Field.ParentParticleIndex)[1]);
            Assert.AreEqual((float)s.ParticleId(0), c.Particles.Floats(Field.ParentParticleId)[1]);
        }

        // Created by ChatGPT/Codex.
        [TestCase("MISSING_PARENT_DO_NOTHING")]
        [TestCase("MISSING_PARENT_KILL")]
        [TestCase("MISSING_PARENT_FIND_NEW")]
        [TestCase("MISSING_PARENT_SAME_INDEX")]
        public void InheritParentV2_HandlesLostAndEmptyParents(string behavior)
        {
            var s = ParentInheritanceTree("{ _class = \"C_OP_InheritFromParentParticlesV2\" m_nMissingParentBehavior = \"" + behavior + "\" }", 2, 2);
            var c = s.Children[0];
            s.Particles.Floats(Field.Radius)[0] = 10f; s.Particles.Floats(Field.Radius)[1] = 20f;
            s.Step(Dt);
            s.Particles.Kill(1); s.Step(Dt);
            Assert.AreEqual(behavior == "MISSING_PARENT_KILL" ? 1 : 2, c.Particles.Count);
            if (c.Particles.Count > 1)
                Assert.AreEqual(behavior == "MISSING_PARENT_DO_NOTHING" ? 20f : 10f, c.Particles.Floats(Field.Radius)[1], 0.001f);
            s.Particles.Kill(0); s.Step(Dt);
            Assert.AreEqual(behavior == "MISSING_PARENT_KILL" ? 0 : 2, c.Particles.Count);
        }

        // Created by ChatGPT/Codex.
        [TestCase(false)]
        [TestCase(true)]
        public void InheritParentV2_SubsamplesAndReverses_WithSourceInterpolationRules(bool reverse)
        {
            var s = ParentInheritanceTree("{ _class = \"C_OP_InheritFromParentParticlesV2\" m_bSubSample = true m_nIncrement = 0.5 " +
                "m_flScale = 2 m_flInterpolation = 0.5 m_flOpStrength = 0.1 m_bReverse = " + (reverse ? "true" : "false") + " }", 3, 2);
            var c = s.Children[0];
            s.Particles.Floats(Field.Radius)[0] = 10f; s.Particles.Floats(Field.Radius)[1] = 30f;
            for (int i = 0; i < 3; i++) c.Particles.Floats(Field.Radius)[i] = 0f;
            s.Step(Dt);
            Assert.AreEqual(reverse ? 30f : 10f, c.Particles.Floats(Field.Radius)[0], 0.001f);
            Assert.AreEqual(20f, c.Particles.Floats(Field.Radius)[1], 0.001f);
            Assert.AreEqual(reverse ? 10f : 30f, c.Particles.Floats(Field.Radius)[2], 0.001f);
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void InheritParentV2_ClampsColorAndAlpha_AndCopiesIntegers()
        {
            var s = ParentInheritanceTree(@"{ _class = ""C_OP_InheritFromParentParticlesV2"" m_nFieldOutput = 6 m_flScale = 2 m_flInterpolation = 2 m_bRandomDistribution = true }
                { _class = ""C_OP_InheritFromParentParticlesV2"" m_nFieldOutput = 7 m_flScale = 2 m_flInterpolation = 2 }
                { _class = ""C_OP_InheritFromParentParticlesV2"" m_nFieldOutput = 14 m_flScale = 99 m_flInterpolation = 0 }", 8, 1);
            var c = s.Children[0];
            s.Particles.Vectors(Field.Color)[0] = new Vector3(0.25f, 2f, -1f);
            s.Particles.Floats(Field.Alpha)[0] = 0.75f;
            s.Particles.Floats(Field.HitboxIndex)[0] = 7f;
            for (int i = 0; i < c.Particles.Count; i++) { c.Particles.Vectors(Field.Color)[i] = Vector3.Zero; c.Particles.Floats(Field.Alpha)[i] = 0f; }
            s.Step(Dt);
            for (int i = 0; i < c.Particles.Count; i++)
            {
                Assert.AreEqual(new Vector3(1f, 2f, 0f), c.Particles.Vectors(Field.Color)[i], "Vector interpolation can extrapolate after clamping the parent color.");
                Assert.AreEqual(1f, c.Particles.Floats(Field.Alpha)[i]);
                Assert.AreEqual(7f, c.Particles.Floats(Field.HitboxIndex)[i]);
            }
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void InheritParentV2_RandomDistributionKeepsEachSelectedParent()
        {
            var s = ParentInheritanceTree(@"{ _class = ""C_OP_InheritFromParentParticlesV2"" m_bRandomDistribution = true }", 12, 3);
            var c = s.Children[0];
            var ids = new float[c.Particles.Count];
            System.Array.Copy(c.Particles.Floats(Field.ParentParticleId), ids, ids.Length);
            Assert.Greater(new System.Collections.Generic.HashSet<float>(ids).Count, 1);
            for (int i = 0; i < 3; i++) s.Particles.Floats(Field.Radius)[i] = 10f * (i + 1);
            Run(s, 0.1f);
            for (int i = 0; i < ids.Length; i++)
            {
                Assert.AreEqual(ids[i], c.Particles.Floats(Field.ParentParticleId)[i]);
                Assert.AreEqual(s.Particles.Floats(Field.Radius)[(int)c.Particles.Floats(Field.ParentParticleIndex)[i]], c.Particles.Floats(Field.Radius)[i]);
            }
        }

        // Created by ChatGPT/Codex.
        [Test]
        public void OriginalAftershockGlow_InheritsDebrisPositionAndFiveTimesItsRadius()
        {
            const string root = "Assets/Art/Vfx/Resources/vfx/";
            const string path = "particles/valve/earthshaker/earthshaker_arcana/earthshaker_arcana_aftershock_v2_flek_glow.vpcf";
            var child = new ParticleSystemDefinition(path, System.IO.File.ReadAllText(root + path + ".txt"), null);
            Assert.IsEmpty(child.Unsupported);
            var parent = new ParticleSystemDefinition("parent.vpcf", "{ m_nBehaviorVersion = 9 m_flConstantLifespan = 10 " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = 2 } ] " +
                "m_Children = [ { m_ChildRef = \"" + path + "\" } ] }", p => child);
            var s = new ParticleSystem(parent, 17);
            s.Step(Dt);
            s.Particles.Floats(Field.Radius)[0] = 10f; s.Particles.Floats(Field.Radius)[1] = 20f;
            s.Particles.Vectors(Field.Position)[0] = new Vector3(50f, 60f, 70f);
            s.Particles.Vectors(Field.Position)[1] = new Vector3(150f, 160f, 170f);
            s.Step(Dt);
            var c = s.Children[0];
            Assert.Greater(c.Particles.Count, 0);
            for (int i = 0; i < c.Particles.Count; i++)
            {
                int index = (int)c.Particles.Floats(Field.ParentParticleIndex)[i];
                Assert.AreEqual(s.Particles.Vectors(Field.Position)[index], c.Particles.Vectors(Field.Position)[i]);
                Assert.AreEqual(s.Particles.Floats(Field.Radius)[index] * 5f, c.Particles.Floats(Field.Radius)[i], 0.001f);
            }
        }
    }
}
