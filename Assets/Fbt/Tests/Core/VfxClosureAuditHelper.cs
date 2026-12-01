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
    /// <summary>
    /// Shared process-wide cache and closure auditor for imported Source 2 <c>.vpcf.txt</c> trees,
    /// texture dependencies, <see cref="KvAudit"/> unread-field checks, and particle finiteness checks.
    /// </summary>
    public static class VfxClosureAuditHelper
    {
        public const string VfxRoot = "Assets/Art/Vfx/Resources/vfx/";
        static readonly Regex VtexPattern = new Regex("resource:\"([^\"]+\\.vtex)\"", RegexOptions.Compiled);

        public static readonly string[] DefaultAllowedUnsupported =
        {
            "C_OP_RenderScreenShake",
        };

        public sealed class CachedEffect
        {
            public ParticleSystemDefinition Def;
            public string[] RawVtexPaths;
            public (string ClassName, string[] Unread)[] OperatorAudits;
        }

        static readonly Dictionary<string, CachedEffect> Cache = new Dictionary<string, CachedEffect>(StringComparer.Ordinal);

        public static void PreloadAll(IEnumerable<string> paths)
        {
            foreach (string path in paths)
                GetCached(path);
        }

        public static ParticleSystemDefinition GetDefinition(string path) => GetCached(path).Def;

        public static CachedEffect GetCached(string path)
        {
            if (Cache.TryGetValue(path, out var existing) && existing != null)
                return existing;

            bool prevAudit = KvAudit.Enabled;
            KvAudit.Enabled = true;
            try
            {
                LoadRecursive(path);
                return Cache[path];
            }
            finally
            {
                KvAudit.Enabled = prevAudit;
            }
        }

        static ParticleSystemDefinition LoadRecursive(string path)
        {
            if (Cache.TryGetValue(path, out var existing))
                return existing?.Def;

            string fullPath = VfxRoot + path + ".txt";
            Assert.IsTrue(File.Exists(fullPath), "Missing imported effect: " + path);
            Cache[path] = null;

            string raw = File.ReadAllText(fullPath);
            var def = new ParticleSystemDefinition(path, raw, LoadRecursive);
            var rawVtex = VtexPattern.Matches(raw).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
            var audits = new List<(string, string[])>();
            foreach (string list in ParticleSystemDefinition.FunctionLists)
            {
                foreach (var data in new Kv(def.Source).List(list).OfType<Dictionary<string, object>>())
                {
                    var kv = new Kv(data);
                    string cls = kv.Str("_class");
                    if (!Functions.IsSupported(cls) || kv.Bool("m_bDisableOperator")) continue;
                    audits.Add((cls, KvAudit.Unread(data).ToArray()));
                }
            }

            Cache[path] = new CachedEffect
            {
                Def = def,
                RawVtexPaths = rawVtex,
                OperatorAudits = audits.ToArray(),
            };
            return def;
        }

        public static IEnumerable<CachedEffect> GetClosure(string rootPath)
        {
            var root = GetCached(rootPath);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<ParticleSystemDefinition>();
            stack.Push(root.Def);
            while (stack.Count > 0)
            {
                var def = stack.Pop();
                if (!visited.Add(def.Path)) continue;
                yield return GetCached(def.Path);
                for (int i = 0; i < def.Children.Count; i++)
                {
                    var c = def.Children[i];
                    if (!c.Disabled && c.Definition != null) stack.Push(c.Definition);
                }
            }
        }

        public static void AssertClosureTexturesAndFields(string rootPath, IReadOnlyCollection<string> allowedUnsupported = null)
        {
            allowedUnsupported ??= DefaultAllowedUnsupported;
            foreach (var entry in GetClosure(rootPath))
            {
                var def = entry.Def;
                CollectionAssert.IsSubsetOf(def.Unsupported, allowedUnsupported, def.Path);
                foreach (string vtex in entry.RawVtexPaths)
                    Assert.IsTrue(File.Exists(VfxRoot + vtex.Replace(".vtex", ".png")), def.Path + " missing tex: " + vtex);
                foreach (string texture in def.Renderers.OfType<SpriteCard>().SelectMany(r => r.Layers).Select(l => l.Texture).Where(t => t != null))
                    Assert.IsTrue(File.Exists(VfxRoot + texture.Replace(".vtex", ".png")), def.Path + " effective tex: " + texture);
                foreach (var (cls, unread) in entry.OperatorAudits)
                    Assert.IsEmpty(unread, def.Path + " " + cls);
            }
        }

        static readonly Field[] VectorFieldsToCheck = { Field.Position, Field.PositionPrevious, Field.Color };

        public static void CheckFinite(ParticleSystem system)
        {
            var b = system.Particles;
            int count = b.Count;
            if (count > 0)
            {
                for (int f = 0; f < VectorFieldsToCheck.Length; f++)
                {
                    var vecs = b.Vectors(VectorFieldsToCheck[f]);
                    for (int i = 0; i < count; i++)
                    {
                        var p = vecs[i];
                        if (!(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)))
                            Assert.Fail(system.Definition.Path);
                    }
                }
                var radii = b.Floats(Field.Radius);
                var alphas = b.Floats(Field.Alpha);
                for (int i = 0; i < count; i++)
                {
                    if (!(float.IsFinite(radii[i]) && float.IsFinite(alphas[i])))
                        Assert.Fail(system.Definition.Path);
                }
            }
            for (int c = 0; c < system.Children.Count; c++)
                CheckFinite(system.Children[c]);
        }
    }
}
