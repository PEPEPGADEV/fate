// Created by ChatGPT/Codex.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using NUnit.Framework;
using UnityEngine;
using Vector3 = System.Numerics.Vector3;

namespace Fbt.Core.Tests
{
    public sealed class MasterVfxTests
    {
        const string Root = "Assets/Art/Vfx/Resources/vfx/";
        static readonly string[] Remaining =
        {
            "C_OP_RenderSound", "C_OP_RenderDeferredLight", "C_OP_ControlpointLight",
            "C_OP_RenderProjected", "C_OP_RenderScreenShake",
        };

        [TestCase("particles/main/vfx/vfx_stun.vpcf")]
        [TestCase("particles/main/masters/q_seal_fadein.vpcf")]
        [TestCase("particles/main/masters/q_w_seal.vpcf")]
        [TestCase("particles/main/masters/e_seal_release.vpcf")]
        [TestCase("particles/units/heroes/hero_obsidian_destroyer/obsidian_destroyer_loadout.vpcf")]
        [TestCase("particles/valve/abaddon/abaddon_death_coil_explosion.vpcf")]
        [TestCase("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_dash.vpcf")]
        [TestCase("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet_start.vpcf")]
        [TestCase("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf")]
        [TestCase("particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_hit_main.vpcf")]
        [TestCase("particles/main/masters/kiritsugu/kiritsugu_f/phantom_assassin_mark_overhead.vpcf")]
        [TestCase("particles/main/masters/rin/rin_f/rin_projectile_start.vpcf")]
        [TestCase("particles/main/masters/rin/rin_f/rin_projectile.vpcf")]
        [TestCase("particles/main/masters/rin/rin_f/rin_explosion_explode_cracker_intact.vpcf")]
        [TestCase("particles/main/masters/ilyasviel/ilyasviel_f/illya_buff_v2.vpcf")]
        [TestCase("particles/main/masters/ilyasviel/ilyasviel_q/heracles_fire_appereance.vpcf")]
        [TestCase("particles/main/masters/ilyasviel/ilyasviel_q/heracles_roar.vpcf")]
        [TestCase("particles/main/masters/ilyasviel/ilyasviel_q/heracles_ground_charge.vpcf")]
        [TestCase("particles/main/masters/ilyasviel/ilyasviel_q/heracles_hit.vpcf")]
        [TestCase("particles/main/masters/len/len_f/len_dash.vpcf")]
        [TestCase("particles/main/masters/len/len_f/len_clone.vpcf")]
        [TestCase("particles/main/masters/len/len_f/ursa_fury_sweep_right.vpcf")]
        public void MasterEffect_HasEveryTextureModelAndField_AndStaysFinite(string path)
        {
            var tableAsset = Resources.Load<ScriptableObject>("vfx/models");
            Assert.IsNotNull(tableAsset, "Missing Resources/vfx/models.asset");
            var findModel = tableAsset.GetType().GetMethod("Find", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);

            var definitions = new Dictionary<string, ParticleSystemDefinition>();
            ParticleSystemDefinition Load(string p)
            {
                if (definitions.TryGetValue(p, out var found)) return found;
                Assert.IsTrue(File.Exists(Root + p + ".txt"), "Missing imported effect: " + p);
                definitions[p] = null;
                return definitions[p] = new ParticleSystemDefinition(p, File.ReadAllText(Root + p + ".txt"), Load);
            }

            KvAudit.Enabled = true;
            try
            {
                var system = new Fbt.Vfx.ParticleSystem(Load(path), 77);
                foreach (var def in definitions.Values.Where(d => d != null))
                {
                    CollectionAssert.IsSubsetOf(def.Unsupported, Remaining, def.Path);
                    foreach (Match texture in Regex.Matches(File.ReadAllText(Root + def.Path + ".txt"), "resource:\"([^\"]+\\.vtex)\""))
                        Assert.IsTrue(File.Exists(Root + texture.Groups[1].Value.Replace(".vtex", ".png")), def.Path + " missing tex: " + texture.Value);
                    foreach (string texture in def.Renderers.OfType<SpriteCard>().SelectMany(r => r.Layers).Select(l => l.Texture).Where(t => t != null))
                        Assert.IsTrue(File.Exists(Root + texture.Replace(".vtex", ".png")), def.Path + " effective tex: " + texture);
                    foreach (var rm in def.Renderers.OfType<RenderModels>())
                        foreach (string mPath in rm.ModelPaths)
                        {
                            if (mPath == "models/development/invisiblebox.vmdl") continue;
                            Assert.IsNotNull(findModel.Invoke(tableAsset, new object[] { mPath }), $"{def.Path} missing VfxModelTable entry for {mPath}");
                        }
                    foreach (string list in ParticleSystemDefinition.FunctionLists)
                        foreach (var data in new Kv(def.Source).List(list).OfType<Dictionary<string, object>>())
                        {
                            var kv = new Kv(data);
                            if (!Functions.IsSupported(kv.Str("_class")) || kv.Bool("m_bDisableOperator")) continue;
                            Assert.IsEmpty(KvAudit.Unread(data).ToArray(), def.Path + " " + kv.Str("_class"));
                        }
                }

                system.SetControlPoint(0, ControlPoint.At(new Vector3(0f, 0f, 160f)));
                system.SetControlPoint(1, ControlPoint.At(new Vector3(1200f, 0f, 0f)));
                system.SetControlPoint(2, ControlPoint.At(new Vector3(500f, 0f, 0f)));
                system.SetControlPoint(3, ControlPoint.At(new Vector3(200f, 0f, 160f)));
                system.SetControlPoint(4, ControlPoint.At(new Vector3(400f, 0f, 160f)));
                for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); CheckFinite(system); }
                system.EndCap();
                for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); CheckFinite(system); }
            }
            finally
            {
                KvAudit.Enabled = false;
            }
        }

        [Test]
        public void PlayEndCapWhenFinished_TriggersEndCapAutomatically_WhenEmissionAndParticlesEnd()
        {
            const string kvFireOnEmission = "<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:vpcf66:version{dd571be4-586e-4f41-8b2d-5bbc969e1c53} -->\n" +
                "{ _class = \"CParticleSystemDefinition\" m_nMaxParticles = 4 m_flConstantLifespan = 5.0 " +
                "m_PreEmissionOperators = [ { _class = \"C_OP_PlayEndCapWhenFinished\" m_bFireOnEmissionEnd = true } ] " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = { m_nType = \"PF_TYPE_LITERAL\" m_flLiteralValue = 1.0 } } ] }";
            var defImmediate = new ParticleSystemDefinition("test_fire_on_emission", kvFireOnEmission, null);
            var sysImmediate = new Fbt.Vfx.ParticleSystem(defImmediate, 1);
            sysImmediate.Step(Simulation.TickDt);
            sysImmediate.Step(Simulation.TickDt);
            Assert.IsTrue(sysImmediate.InEndCap, "m_bFireOnEmissionEnd = true enters EndCap as soon as burst finishes");

            const string kvWaitParticles = "<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:vpcf66:version{dd571be4-586e-4f41-8b2d-5bbc969e1c53} -->\n" +
                "{ _class = \"CParticleSystemDefinition\" m_nMaxParticles = 4 m_flConstantLifespan = 0.2 " +
                "m_PreEmissionOperators = [ { _class = \"C_OP_PlayEndCapWhenFinished\" } ] " +
                "m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = { m_nType = \"PF_TYPE_LITERAL\" m_flLiteralValue = 1.0 } } ] " +
                "m_Operators = [ { _class = \"C_OP_Decay\" } ] }";
            var defDecay = new ParticleSystemDefinition("test_wait_decay", kvWaitParticles, null);
            var sysDecay = new Fbt.Vfx.ParticleSystem(defDecay, 2);
            sysDecay.Step(Simulation.TickDt);
            Assert.IsFalse(sysDecay.InEndCap, "Stays out of EndCap while particle is alive");
            for (int i = 0; i < 20; i++) sysDecay.Step(Simulation.TickDt);
            Assert.IsTrue(sysDecay.InEndCap, "Enters EndCap automatically once all particles decay");
        }

        [Test]
        public void StunVfx_OrbitsAboveCp0_AndFinishesOnEndCap()
        {
            var definitions = new Dictionary<string, ParticleSystemDefinition>();
            ParticleSystemDefinition Load(string p)
            {
                if (definitions.TryGetValue(p, out var found)) return found;
                definitions[p] = null;
                return definitions[p] = new ParticleSystemDefinition(p, File.ReadAllText(Root + p + ".txt"), Load);
            }

            var system = new Fbt.Vfx.ParticleSystem(Load("particles/main/vfx/vfx_stun.vpcf"), 42);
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

        static void CheckFinite(Fbt.Vfx.ParticleSystem system)
        {
            var b = system.Particles;
            foreach (var field in new[] { Field.Position, Field.PositionPrevious, Field.Color })
                for (int i = 0; i < b.Count; i++)
                {
                    var p = b.Vectors(field)[i];
                    Assert.IsFalse(float.IsNaN(p.X) || float.IsInfinity(p.X)
                        || float.IsNaN(p.Y) || float.IsInfinity(p.Y)
                        || float.IsNaN(p.Z) || float.IsInfinity(p.Z), system.Definition.Path);
                }
            foreach (var child in system.Children) CheckFinite(child);
        }
    }
}
