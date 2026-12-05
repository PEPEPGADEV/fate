using System;
using System.Collections.Generic;
using System.Linq;
using Fbt.Core;
using Fbt.Core.Tests;
using Fbt.Vfx;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace Fbt.View.Tests
{
    [Category("AssetAudit")]
    public sealed class MasterVfxTests
    {
        static readonly string[] AllPaths =
        {
            "particles/main/vfx/vfx_stun.vpcf",
            "particles/main/masters/q_seal_fadein.vpcf",
            "particles/main/masters/q_w_seal.vpcf",
            "particles/main/masters/e_seal_release.vpcf",
            "particles/units/heroes/hero_obsidian_destroyer/obsidian_destroyer_loadout.vpcf",
            "particles/valve/abaddon/abaddon_death_coil_explosion.vpcf",
            "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_dash.vpcf",
            "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet_start.vpcf",
            "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf",
            "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_hit_main.vpcf",
            "particles/main/masters/kiritsugu/kiritsugu_f/phantom_assassin_mark_overhead.vpcf",
            "particles/main/masters/rin/rin_f/rin_projectile_start.vpcf",
            "particles/main/masters/rin/rin_f/rin_projectile.vpcf",
            "particles/main/masters/rin/rin_f/rin_explosion_explode_cracker_intact.vpcf",
            "particles/main/masters/ilyasviel/ilyasviel_f/illya_buff_v2.vpcf",
            "particles/main/masters/ilyasviel/ilyasviel_q/heracles_fire_appereance.vpcf",
            "particles/main/masters/ilyasviel/ilyasviel_q/heracles_roar.vpcf",
            "particles/main/masters/ilyasviel/ilyasviel_q/heracles_ground_charge.vpcf",
            "particles/main/masters/ilyasviel/ilyasviel_q/heracles_hit.vpcf",
            "particles/main/masters/len/len_f/len_dash.vpcf",
            "particles/main/masters/len/len_f/len_clone.vpcf",
            "particles/main/masters/len/len_f/ursa_fury_sweep_right.vpcf",
            "particles/main/masters/shiro/shiro_f/shirou_f_main.vpcf",
        };

        VfxModelTable modelTable;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            modelTable = Resources.Load<VfxModelTable>("vfx/models");
            VfxClosureAuditHelper.PreloadAll(AllPaths);
            VfxClosureAuditHelper.PreloadAll(new[] { "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf" });
        }

        [TestCaseSource(nameof(AllPaths))]
        public void MasterEffect_HasEveryTextureModelAndField_AndStaysFinite(string path)
        {
            Assert.IsNotNull(modelTable, "Missing Resources/vfx/models.asset");
            VfxClosureAuditHelper.AssertClosureTexturesAndFields(path);

            foreach (var entry in VfxClosureAuditHelper.GetClosure(path))
            {
                var def = entry.Def;
                foreach (var rm in def.Renderers.OfType<RenderModels>())
                    foreach (string mPath in rm.ModelPaths)
                    {
                        if (mPath == "models/development/invisiblebox.vmdl") continue;
                        Assert.IsNotNull(modelTable.Find(mPath), $"{def.Path} missing VfxModelTable entry for {mPath}");
                    }
            }

            var system = new ParticleSystem(VfxClosureAuditHelper.GetDefinition(path), 77);
            system.SetControlPoint(0, ControlPoint.At(new Vector3(0f, 0f, 160f)));
            system.SetControlPoint(1, ControlPoint.At(new Vector3(1200f, 0f, 0f)));
            system.SetControlPoint(2, ControlPoint.At(new Vector3(500f, 0f, 0f)));
            system.SetControlPoint(3, ControlPoint.At(new Vector3(200f, 0f, 160f)));
            system.SetControlPoint(4, ControlPoint.At(new Vector3(400f, 0f, 160f)));
            for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); VfxClosureAuditHelper.CheckFinite(system); }
            system.EndCap();
            for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); VfxClosureAuditHelper.CheckFinite(system); }
        }

        [Test]
        public void PlayEndCapWhenFinished_TriggersEndCapAutomatically_WhenEmissionAndParticlesEnd()
        {
            const string kvFireOnEmission = "<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:vpcf66:version{dd571be4-586e-4f41-8b2d-5bbc969e1c53} -->\n" +
                "{ _class = \"CParticleSystemDefinition\" m_nMaxParticles = 4 m_flConstantLifespan = 5.0 " +
                "m_PreEmissionOperators = [ { _class = \"C_OP_PlayEndCapWhenFinished\" m_bFireOnEmissionEnd = true } ] " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = { m_nType = \"PF_TYPE_LITERAL\" m_flLiteralValue = 1.0 } } ] }";
            var defImmediate = new ParticleSystemDefinition("test_fire_on_emission", kvFireOnEmission, null);
            var sysImmediate = new ParticleSystem(defImmediate, 1);
            sysImmediate.Step(Simulation.TickDt);
            sysImmediate.Step(Simulation.TickDt);
            Assert.IsTrue(sysImmediate.InEndCap, "m_bFireOnEmissionEnd = true enters EndCap as soon as burst finishes");

            const string kvWaitParticles = "<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:vpcf66:version{dd571be4-586e-4f41-8b2d-5bbc969e1c53} -->\n" +
                "{ _class = \"CParticleSystemDefinition\" m_nMaxParticles = 4 m_flConstantLifespan = 0.2 " +
                "m_PreEmissionOperators = [ { _class = \"C_OP_PlayEndCapWhenFinished\" } ] " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = { m_nType = \"PF_TYPE_LITERAL\" m_flLiteralValue = 1.0 } } ] " +
                "m_Operators = [ { _class = \"C_OP_Decay\" } ] }";
            var defDecay = new ParticleSystemDefinition("test_wait_decay", kvWaitParticles, null);
            var sysDecay = new ParticleSystem(defDecay, 2);
            sysDecay.Step(Simulation.TickDt);
            Assert.IsFalse(sysDecay.InEndCap, "Stays out of EndCap while particle is alive");
            for (int i = 0; i < 20; i++) sysDecay.Step(Simulation.TickDt);
            Assert.IsTrue(sysDecay.InEndCap, "Enters EndCap automatically once all particles decay");
        }

        [Test]
        public void StunVfx_OrbitsAboveCp0_AndFinishesOnEndCap()
        {
            var system = new ParticleSystem(VfxClosureAuditHelper.GetDefinition("particles/main/vfx/vfx_stun.vpcf"), 42);
            var cp0 = new Vector3(100f, 200f, 180f);
            system.SetControlPoint(0, ControlPoint.At(cp0));
            system.Step(Simulation.TickDt);

            Assert.AreEqual(1f, system.SimulationRate, 1e-4f, "Unset CP59 must keep default 1x simulation rate.");
            Assert.AreEqual(2, system.Children.Count, "Expected halo and orbit children.");
            var halo = system.Children[0];
            var orbit = system.Children[1];
            Assert.AreEqual(11, halo.Particles.Count, "Halo ring should emit 11 particles.");
            Assert.AreEqual(1, orbit.Particles.Count, "Orbit should emit 1 orbiting particle.");

            var p0 = orbit.Particles.Vectors(Field.Position)[0];
            Assert.AreEqual(cp0.Z + 35f, p0.Z, 0.5f, "Orbit should sit +35 Source units above CP0.");
            for (int i = 0; i < 12; i++) system.Step(Simulation.TickDt);
            var p1 = orbit.Particles.Vectors(Field.Position)[0];
            Assert.Greater(Vector3.Distance(p0, p1), 20f, "Orbit particle should rotate around CP0.");
            Assert.Greater(orbit.Children[0].Particles.Count, 0, "Orbit rope child should emit along CP4.");

            system.EndCap();
            for (int i = 0; i < 120 && !system.IsFinished; i++) system.Step(Simulation.TickDt);
            Assert.IsTrue(system.IsFinished, "vfx_stun should finish cleanly after EndCap.");
        }

        [Test]
        public void IkkiEProjectile_FollowsStairsElevation_WhenCp1UsesUnitViewsSlopeLookAhead()
        {
            static float StairHeight(float x, float _) =>
                x <= 100f ? 128f : x >= 500f ? 328f : 128f + 0.5f * (x - 100f);

            var def = VfxClosureAuditHelper.GetDefinition("particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf");
            Assert.IsEmpty(def.Unsupported);
            var sys = new ParticleSystem(def, 42);
            sys.SetGroundHeight(StairHeight);
            sys.SetControlPointPosition(0, new Vector3(0f, 0f, StairHeight(0f, 0f)));

            const float dt = 1f / 60f;
            const float speed = 1200f;
            for (int tick = 0; tick < 30; tick++)
            {
                var simPos = new Vector2((tick + 1) * speed * dt, 0f);
                UnitViews.EvaluateProjectileSlopeLookAhead(
                    simPos, Vector2.UnitX, speed, StairHeight,
                    out _, out var targetSim, out float gTarget, out float slopeScale, maxScale: 1.35f);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget));
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);

                var particlePos = sys.Particles.Vectors(Field.Position)[0];
                Assert.That(Math.Abs(particlePos.Z - StairHeight(particlePos.X, particlePos.Y)), Is.LessThan(25f));
            }

            var endPos = sys.Particles.Vectors(Field.Position)[0];
            Assert.That(endPos.X, Is.GreaterThan(500f));
            Assert.That(endPos.Z, Is.EqualTo(328f).Within(15f));
        }

        [TestCase(1f / 60f, 0f, 45)]
        [TestCase(0.0035f * 0.1f, 0.3f, 200)]
        public void KiritsuguBullet_NeverReversesOrFlipsGlowTrail_AtNormalAndSlowTimeScale(float dt, float slope, int steps)
        {
            var sys = new ParticleSystem(VfxClosureAuditHelper.GetDefinition("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf"), 42);
            const float speed = KiritsuguShot.BulletSpeed;
            const float heightOffset = 160f;
            var dir2 = Vector2.Normalize(new Vector2(0.8f, 0.6f));
            var dirHoriz = new Vector3(dir2.X, dir2.Y, 0f);
            float GroundAt(float x, float y) => 128f + slope * x;

            sys.SetControlPointPosition(0, new Vector3(0f, 0f, GroundAt(0f, 0f) + heightOffset));
            sys.SetControlPointDirection(0, dirHoriz);

            for (int step = 0; step < steps; step++)
            {
                var simXy = dir2 * ((step + 1) * speed * dt);
                UnitViews.EvaluateProjectileSlopeLookAhead(
                    simXy, dir2, speed, GroundAt,
                    out float gNow, out var targetSim, out float gTarget, out float slopeScale);
                var pNow = new Vector3(simXy.X, simXy.Y, gNow + heightOffset);
                sys.SetControlPointPosition(3, pNow);
                sys.SetControlPointDirection(3, dirHoriz);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                sys.SetControlPointDirection(1, dirHoriz);
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);

                Assert.AreEqual(1, sys.Particles.Count);
                var bulletPos = sys.Particles.Vectors(Field.Position)[0];
                var bulletPrev = sys.Particles.Vectors(Field.PositionPrevious)[0];
                var bulletMove = bulletPos - bulletPrev;
                var expectedDir = Vector3.Normalize(new Vector3(dir2.X, dir2.Y, slope * dir2.X));
                if (bulletMove.LengthSquared() > 1e-6f)
                    Assert.That(Vector3.Dot(Vector3.Normalize(bulletMove), expectedDir), Is.GreaterThan(0.95f),
                        $"Bullet reversed at step {step}");
                Assert.That(Vector3.Distance(bulletPos, pNow), Is.LessThan(40f),
                    $"Bullet drifted from simPos at step {step}");

                var glow = sys.Children[0];
                var glowMove = glow.Particles.Vectors(Field.Position)[0] - glow.Particles.Vectors(Field.PositionPrevious)[0];
                if (glowMove.LengthSquared() > 1e-6f)
                    Assert.That(Vector3.Dot(Vector3.Normalize(glowMove), expectedDir), Is.GreaterThan(0.95f),
                        $"Glow trail flipped at step {step}");
            }
        }

        [Test]
        public void KiritsuguBullet_StaysSmoothOverHeightmapCracksAndCurbs()
        {
            var sys = new ParticleSystem(VfxClosureAuditHelper.GetDefinition("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf"), 42);
            const float speed = KiritsuguShot.BulletSpeed;
            const float heightOffset = 160f;
            const float dt = 1f / 60f;

            static float StreetWithCracksAndCurb(float x, float _)
            {
                if (x >= 240f && x < 272f) return 47f;
                if (x >= 272f && x < 304f) return 80f;
                return x >= 600f ? 148f : 128f;
            }

            sys.SetControlPointPosition(0, new Vector3(0f, 0f, StreetWithCracksAndCurb(0f, 0f) + heightOffset));
            sys.SetControlPointDirection(0, Vector3.UnitX);

            float maxCrackPitchDeg = 0f;
            float maxPitchDeg = 0f;
            for (int tick = 0; tick < 50; tick++)
            {
                var simXy = new Vector2((tick + 1) * speed * dt, 0f);
                UnitViews.EvaluateProjectileSlopeLookAhead(
                    simXy, Vector2.UnitX, speed, StreetWithCracksAndCurb,
                    out float gNow, out var targetSim, out float gTarget, out float slopeScale);
                var pNow = new Vector3(simXy.X, 0f, gNow + heightOffset);
                sys.SetControlPointPosition(3, pNow);
                sys.SetControlPointDirection(3, Vector3.UnitX);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                sys.SetControlPointDirection(1, Vector3.UnitX);
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);

                var bulletPos = sys.Particles.Vectors(Field.Position)[0];
                var bulletPrev = sys.Particles.Vectors(Field.PositionPrevious)[0];
                var mv = bulletPos - bulletPrev;
                float horiz = MathF.Sqrt(mv.X * mv.X + mv.Y * mv.Y);
                if (horiz > 1e-4f)
                {
                    float pitchDeg = MathF.Atan2(MathF.Abs(mv.Z), horiz) * (180f / MathF.PI);
                    if (simXy.X < 450f && pitchDeg > maxCrackPitchDeg) maxCrackPitchDeg = pitchDeg;
                    if (pitchDeg > maxPitchDeg) maxPitchDeg = pitchDeg;
                }
                Assert.That(bulletPos.Z, Is.InRange(128f + heightOffset - 2f, 148f + heightOffset + 2f));
            }
            Assert.That(maxCrackPitchDeg, Is.LessThan(1f));
            Assert.That(maxPitchDeg, Is.LessThan(15f));
        }

        [Test]
        public void ElevatedProjectiles_ClimbUphillStairsAndCliffsWithoutGoingUnderground()
        {
            static float RyuudouStairs(float x, float _) =>
                x <= 150f ? 256f : x >= 1150f ? 768f : 256f + (x - 150f) * 0.512f;
            static float SheerCliff(float x, float _) => x < 250f ? 256f : 512f;

            string[] vpcfs =
            {
                "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf",
                "particles/main/masters/rin/rin_f/rin_projectile.vpcf",
            };
            float[] speeds = { KiritsuguShot.BulletSpeed, RinBarrage.BarrageSpeed };
            const float heightOffset = 160f;
            const float dt = 1f / 60f;

            void RunCase(string vpcf, float speed, Func<float, float, float> ground, int ticks, float expectedTopGround)
            {
                var sys = new ParticleSystem(VfxClosureAuditHelper.GetDefinition(vpcf), 42);
                sys.SetControlPointPosition(0, new Vector3(0f, 0f, ground(0f, 0f) + heightOffset));
                sys.SetControlPointDirection(0, Vector3.UnitX);

                float endZ = 0f;
                for (int tick = 0; tick < ticks; tick++)
                {
                    var simXy = new Vector2((tick + 1) * speed * dt, 0f);
                    UnitViews.EvaluateProjectileSlopeLookAhead(
                        simXy, Vector2.UnitX, speed, ground,
                        out float gNow, out var targetSim, out float gTarget, out float slopeScale);
                    var pNow = new Vector3(simXy.X, 0f, gNow + heightOffset);
                    sys.SetControlPointPosition(3, pNow);
                    sys.SetControlPointDirection(3, Vector3.UnitX);
                    sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                    sys.SetControlPointDirection(1, Vector3.UnitX);
                    sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                    sys.Step(dt);

                    var pos = sys.Particles.Vectors(Field.Position)[0];
                    var prev = sys.Particles.Vectors(Field.PositionPrevious)[0];
                    Assert.Greater(pos.Z, ground(pos.X, pos.Y) + 40f);
                    var mv = pos - prev;
                    if (mv.LengthSquared() > 1e-6f) Assert.Greater(mv.X, 0f);
                    endZ = pos.Z;
                }
                Assert.GreaterOrEqual(endZ, expectedTopGround + heightOffset - 30f);
            }

            for (int i = 0; i < vpcfs.Length; i++)
            {
                RunCase(vpcfs[i], speeds[i], RyuudouStairs, 65, 768f);
                RunCase(vpcfs[i], speeds[i], SheerCliff, 35, 512f);
            }
        }

        [Test]
        public void RinProjectileTrail_TiltsAlong3DUphillSlope()
        {
            const float slope = 0.512f;
            float Ground(float x, float _) => 256f + slope * x;

            var def = VfxClosureAuditHelper.GetDefinition("particles/main/masters/rin/rin_f/rin_projectile.vpcf");
            Assert.IsEmpty(def.Unsupported);
            var sys = new ParticleSystem(def, 42);
            const float speed = RinBarrage.BarrageSpeed;
            const float heightOffset = 160f;
            const float dt = 1f / 60f;

            sys.SetControlPointPosition(0, new Vector3(0f, 0f, Ground(0f, 0f) + heightOffset));
            sys.SetControlPointDirection(0, Vector3.UnitX);

            for (int tick = 0; tick < 20; tick++)
            {
                var simXy = new Vector2((tick + 1) * speed * dt, 0f);
                UnitViews.EvaluateProjectileSlopeLookAhead(
                    simXy, Vector2.UnitX, speed, Ground,
                    out float gNow, out var targetSim, out float gTarget, out float slopeScale);
                var pNow = new Vector3(simXy.X, 0f, gNow + heightOffset);
                sys.SetControlPointPosition(3, pNow);
                sys.SetControlPointDirection(3, Vector3.UnitX);
                sys.SetControlPointPosition(1, new Vector3(targetSim.X, targetSim.Y, gTarget + heightOffset));
                sys.SetControlPointDirection(1, Vector3.UnitX);
                sys.SetControlPointPosition(2, new Vector3(speed * slopeScale, 0f, 0f));
                sys.Step(dt);
            }

            var ctx = new RenderContext
            {
                Camera = new RenderView
                {
                    Location = new Vector3(300f, -600f, 800f),
                    Forward = Vector3.Normalize(new Vector3(0f, 0.8f, -0.6f)),
                    Right = Vector3.UnitX,
                    Up = Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f)),
                    ProjectionM22 = 1.5f,
                    WindowSize = new Vector2(1280f, 720f),
                }
            };

            var selfChild = sys.Children.First(c => c.Definition.Path.EndsWith("rin_projectile_self.vpcf", StringComparison.Ordinal));
            var cards = new List<CardInstance>();
            selfChild.Definition.Renderers.OfType<RenderSprites>().First().Fill(selfChild, ctx, cards);
            Assert.GreaterOrEqual(cards.Count, 4);
            foreach (var card in cards)
            {
                Assert.Greater(card.AxisU.X, 0f);
                Assert.Greater(card.AxisU.Z, 0f);
                Assert.AreEqual(slope, MathF.Abs(card.AxisU.Z / card.AxisU.X), 0.15f);
            }

            var glowChild = sys.Children.First(c => c.Definition.Path.EndsWith("rin_projectile_glow.vpcf", StringComparison.Ordinal));
            var trails = new List<TrailInstance>();
            glowChild.Definition.Renderers.OfType<RenderTrails>().First().Fill(glowChild, ctx, trails);
            Assert.AreEqual(1, trails.Count);
            Assert.Less(trails[0].AxisV.X, 0f);
            Assert.Less(trails[0].AxisV.Z, 0f);
            Assert.AreEqual(slope, MathF.Abs(trails[0].AxisV.Z / trails[0].AxisV.X), 0.15f);
        }
    }
}
