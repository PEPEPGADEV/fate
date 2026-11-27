// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuFParticleTests
    {
        const string Root = "Assets/Art/Vfx/Resources/vfx/";
        // shortcut: dynamic particle lighting still needs its renderer integration; model/bone operators are supported.
        static readonly string[] Remaining = { "C_OP_RenderSound", "C_OP_RenderDeferredLight", "C_OP_ControlpointLight",
            // Created by ChatGPT/Codex: T shares E's landing decals; particle camera shake awaits the view integration.
            "C_OP_RenderProjected", "C_OP_RenderScreenShake" };

        [TestCase("particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_f/zenitsu_range.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_f/zenitsu_precast_a.vpcf")]
        [TestCase("particles/main/vfx/warning/zenitsu_f.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_shared/zenitsu_charge.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_g/zenitsu_g_release.vpcf")]
        // Created by ChatGPT/Codex: R's original hit impulse and both shared dash trees.
        [TestCase("particles/main/vfx/vfx_hit_impulse.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf")]
        // Created by ChatGPT/Codex: T's opening, pass trail/endcap and charge seal.
        [TestCase("particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_r/zen_dash_lightning.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf")]
        // Created by ChatGPT/Codex: G's blink, arena lightning and enlarged Q trail.
        [TestCase("particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf")]
        [TestCase("particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf")]
        public void OriginalEffect_HasEveryTexture_ReadsItsFields_AndStaysFinite(string path)
        {
            var definitions = new Dictionary<string, ParticleSystemDefinition>();
            ParticleSystemDefinition Load(string p)
            {
                if (definitions.TryGetValue(p, out var found)) return found;
                Assert.IsTrue(File.Exists(Root + p + ".txt"), p);
                definitions[p] = null;
                return definitions[p] = new ParticleSystemDefinition(p, File.ReadAllText(Root + p + ".txt"), Load);
            }
            KvAudit.Enabled = true;
            try
            {
                var system = new ParticleSystem(Load(path), 42);
                foreach (var def in definitions.Values.Where(d => d != null))
                {
                    CollectionAssert.IsSubsetOf(def.Unsupported, Remaining, def.Path);
                    foreach (Match texture in Regex.Matches(File.ReadAllText(Root + def.Path + ".txt"), "resource:\"([^\"]+\\.vtex)\""))
                        Assert.IsTrue(File.Exists(Root + texture.Groups[1].Value.Replace(".vtex", ".png")), texture.Value);
                    // Created by ChatGPT/Codex: omitted texture fields still use each renderer's stock defaults.
                    foreach (string texture in def.Renderers.OfType<SpriteCard>().SelectMany(r => r.Layers).Select(l => l.Texture).Where(t => t != null))
                        Assert.IsTrue(File.Exists(Root + texture.Replace(".vtex", ".png")), def.Path + " effective texture: " + texture);
                    foreach (string list in ParticleSystemDefinition.FunctionLists)
                        foreach (var data in new Kv(def.Source).List(list).OfType<Dictionary<string, object>>())
                        {
                            var kv = new Kv(data);
                            if (!Functions.IsSupported(kv.Str("_class")) || kv.Bool("m_bDisableOperator")) continue;
                            Assert.IsEmpty(KvAudit.Unread(data).ToArray(), def.Path + " " + kv.Str("_class"));
                        }
                }
                system.SetControlPoint(0, ControlPoint.At(Vector3.Zero));
                system.SetControlPoint(1, ControlPoint.At(new Vector3(0f, 0f, 1400f)));
                system.SetControlPoint(2, ControlPoint.At(new Vector3(1000f, 0f, 0f)));
                system.SetControlPoint(4, ControlPoint.At(Vector3.One * 255f));
                system.SetControlPoint(6, ControlPoint.At(Vector3.UnitX));
                for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); Check(system); }
                system.EndCap();
                for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); Check(system); }
            }
            finally { KvAudit.Enabled = false; }
        }

        static void Check(ParticleSystem system)
        {
            var b = system.Particles;
            foreach (var field in new[] { Field.Position, Field.PositionPrevious, Field.Color })
                for (int i = 0; i < b.Count; i++)
                {
                    var p = b.Vectors(field)[i];
                    Assert.IsFalse(float.IsNaN(p.X) || float.IsInfinity(p.X) || float.IsNaN(p.Y) || float.IsInfinity(p.Y) || float.IsNaN(p.Z) || float.IsInfinity(p.Z), system.Definition.Path);
                }
            foreach (var child in system.Children) Check(child);
        }
    }
}
