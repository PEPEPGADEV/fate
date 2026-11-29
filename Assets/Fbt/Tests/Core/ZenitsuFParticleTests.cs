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
        static readonly Regex VtexPattern = new Regex("resource:\"([^\"]+\\.vtex)\"", RegexOptions.Compiled);
        // shortcut: dynamic particle lighting still needs its renderer integration; model/bone operators are supported.
        static readonly string[] Remaining =
        {
            "C_OP_RenderSound", "C_OP_RenderDeferredLight", "C_OP_ControlpointLight",
            // Created by ChatGPT/Codex: T shares E's landing decals; particle camera shake awaits the view integration.
            "C_OP_RenderProjected", "C_OP_RenderScreenShake",
        };

        static readonly string[] AllPaths =
        {
            "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_range.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_precast_a.vpcf",
            "particles/main/vfx/warning/zenitsu_f.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_shared/zenitsu_charge.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_g_release.vpcf",
            // Created by ChatGPT/Codex: R's original hit impulse and both shared dash trees.
            "particles/main/vfx/vfx_hit_impulse.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf",
            // Created by ChatGPT/Codex: T's opening, pass trail/endcap and charge seal.
            "particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_r/zen_dash_lightning.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
            // Created by ChatGPT/Codex: G's blink, arena lightning and enlarged Q trail.
            "particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf",
        };

        sealed class CachedEffect
        {
            public ParticleSystemDefinition Def;
            public string[] RawVtexPaths;
            public (string ClassName, string[] Unread)[] OperatorAudits;
        }

        Dictionary<string, CachedEffect> cachedEffects;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            cachedEffects = new Dictionary<string, CachedEffect>(StringComparer.Ordinal);

            ParticleSystemDefinition Load(string p)
            {
                if (cachedEffects.TryGetValue(p, out var existing)) return existing?.Def;
                Assert.IsTrue(File.Exists(Root + p + ".txt"), p);
                cachedEffects[p] = null;
                string raw = File.ReadAllText(Root + p + ".txt");
                var def = new ParticleSystemDefinition(p, raw, Load);
                var rawVtex = VtexPattern.Matches(raw).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
                var audits = new List<(string, string[])>();
                foreach (string list in ParticleSystemDefinition.FunctionLists)
                    foreach (var data in new Kv(def.Source).List(list).OfType<Dictionary<string, object>>())
                    {
                        var kv = new Kv(data);
                        string cls = kv.Str("_class");
                        if (!Functions.IsSupported(cls) || kv.Bool("m_bDisableOperator")) continue;
                        audits.Add((cls, KvAudit.Unread(data).ToArray()));
                    }
                cachedEffects[p] = new CachedEffect
                {
                    Def = def,
                    RawVtexPaths = rawVtex,
                    OperatorAudits = audits.ToArray(),
                };
                return def;
            }

            KvAudit.Enabled = true;
            try
            {
                for (int i = 0; i < AllPaths.Length; i++) Load(AllPaths[i]);
            }
            finally
            {
                KvAudit.Enabled = false;
            }
        }

        IEnumerable<CachedEffect> GetClosure(string rootPath)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<ParticleSystemDefinition>();
            stack.Push(cachedEffects[rootPath].Def);
            while (stack.Count > 0)
            {
                var def = stack.Pop();
                if (!visited.Add(def.Path)) continue;
                yield return cachedEffects[def.Path];
                for (int i = 0; i < def.Children.Count; i++)
                {
                    var c = def.Children[i];
                    if (!c.Disabled && c.Definition != null) stack.Push(c.Definition);
                }
            }
        }

        [TestCaseSource(nameof(AllPaths))]
        public void OriginalEffect_HasEveryTexture_ReadsItsFields_AndStaysFinite(string path)
        {
            foreach (var entry in GetClosure(path))
            {
                var def = entry.Def;
                CollectionAssert.IsSubsetOf(def.Unsupported, Remaining, def.Path);
                foreach (string vtex in entry.RawVtexPaths)
                    Assert.IsTrue(File.Exists(Root + vtex.Replace(".vtex", ".png")), vtex);
                // Created by ChatGPT/Codex: omitted texture fields still use each renderer's stock defaults.
                foreach (string texture in def.Renderers.OfType<SpriteCard>().SelectMany(r => r.Layers).Select(l => l.Texture).Where(t => t != null))
                    Assert.IsTrue(File.Exists(Root + texture.Replace(".vtex", ".png")), def.Path + " effective texture: " + texture);
                foreach (var (cls, unread) in entry.OperatorAudits)
                    Assert.IsEmpty(unread, def.Path + " " + cls);
            }

            var system = new ParticleSystem(cachedEffects[path].Def, 42);
            system.SetControlPoint(0, ControlPoint.At(Vector3.Zero));
            system.SetControlPoint(1, ControlPoint.At(new Vector3(0f, 0f, 1400f)));
            system.SetControlPoint(2, ControlPoint.At(new Vector3(1000f, 0f, 0f)));
            system.SetControlPoint(4, ControlPoint.At(Vector3.One * 255f));
            system.SetControlPoint(6, ControlPoint.At(Vector3.UnitX));
            for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); Check(system); }
            system.EndCap();
            for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); Check(system); }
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
