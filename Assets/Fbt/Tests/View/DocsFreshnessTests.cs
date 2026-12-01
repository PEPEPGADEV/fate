using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Fbt.Core;
using Fbt.Tools;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.View.Tests
{
    // The docs are the memory of future agent sessions. This keeps them honest: every
    // backticked type, member, namespace, filename or repo path they name must exist in the code.
    [Category("AssetAudit")]
    public class DocsFreshnessTests
    {
        // URP inspector setting, Unity magic message, and test runner modes that are not types in the allowlist.
        static readonly HashSet<string> Ignore = new HashSet<string>(StringComparer.Ordinal)
        {
            "Depth", "LateUpdate", "EditMode", "PlayMode",
        };

        static readonly HashSet<string> AllowedAssemblies = new HashSet<string>(StringComparer.Ordinal)
        {
            "UnityEngine.CoreModule",
            "UnityEngine.AudioModule",
            "UnityEngine.AnimationModule",
            "UnityEngine.IMGUIModule",
            "UnityEngine.UIElementsModule",
            "UnityEngine.PhysicsModule",
            "UnityEditor.CoreModule",
            "Unity.InputSystem",
            "Unity.RenderPipelines.Universal.Runtime",
            "Unity.RenderPipelines.Core.Runtime",
            "FishNet.Runtime",
            "System.Numerics",
        };

        static readonly Regex Frontmatter = new Regex(@"\A---\r?\n[\s\S]*?\r?\n---\r?\n", RegexOptions.Compiled);
        static readonly Regex Backticked = new Regex("`([^`\\n]+)`", RegexOptions.Compiled);
        static readonly Regex Identifier = new Regex(@"^[A-Z][A-Za-z0-9_]*(\.[A-Z][A-Za-z0-9_]*)*$", RegexOptions.Compiled);
        static readonly Regex RepoPath = new Regex(@"^(Assets|Packages|ProjectSettings|docs|\.agents)/[^*{}<>\s]+$", RegexOptions.Compiled);
        static readonly Regex BareSourceFile = new Regex(@"^[A-Za-z0-9_.]+\.(cs|shader|hlsl|uss|uxml|asmdef)$", RegexOptions.Compiled);

        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

        static (Dictionary<string, List<Type>> Types, HashSet<string> Namespaces)? cachedLookup;

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static IEnumerable<string> DocFiles()
        {
            yield return Path.Combine(Root, "AGENTS.md");
            foreach (var single in new[] { "README.md", Path.Combine(".agents", "skills", "handoff", "SKILL.md") })
            {
                var fullSingle = Path.Combine(Root, single);
                if (File.Exists(fullSingle)) yield return fullSingle;
            }
            foreach (var dir in new[] { "docs", Path.Combine(".agents", "rules") })
            {
                var full = Path.Combine(Root, dir);
                if (!Directory.Exists(full)) continue;
                foreach (var f in Directory.GetFiles(full, "*.md", SearchOption.AllDirectories))
                {
                    if (string.Equals(Path.GetFileName(f), "API_INDEX.md", StringComparison.OrdinalIgnoreCase))
                        continue;
                    yield return f;
                }
            }
        }

        static (Dictionary<string, List<Type>> Types, HashSet<string> Namespaces) GetLookup()
        {
            if (cachedLookup.HasValue) return cachedLookup.Value;

            var types = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
            var namespaces = new HashSet<string>(StringComparer.Ordinal)
            {
                "System", "System.IO", "System.Numerics", "UnityEngine", "UnityEditor",
            };

            void Register(Type t, string alias = null)
            {
                string name = alias ?? StripArity(t.Name);
                if (!types.TryGetValue(name, out var list)) types[name] = list = new List<Type>();
                list.Add(t);
                if (t.Namespace != null) namespaces.Add(t.Namespace);
            }

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.IsDynamic) continue;
                string asmName = asm.GetName().Name;
                if (asmName == null || (!asmName.StartsWith("Fbt.", StringComparison.Ordinal) && !AllowedAssemblies.Contains(asmName)))
                    continue;

                Type[] all;
                try { all = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { all = e.Types.Where(t => t != null).ToArray(); }
                for (int i = 0; i < all.Length; i++) Register(all[i]);
            }

            Register(typeof(AppDomain));
            Register(typeof(Guid));
            Register(typeof(ObjectDisposedException));
            Register(typeof(ThreadStaticAttribute));
            Register(typeof(ThreadStaticAttribute), "ThreadStatic");
            Register(typeof(BinaryPrimitives));
            Register(typeof(System.Numerics.Vector2));
            Register(typeof(System.Numerics.Vector3));
            Register(typeof(System.Numerics.Vector4));
            Register(typeof(System.Numerics.Matrix4x4));
            Register(typeof(System.Numerics.Quaternion));

            cachedLookup = (types, namespaces);
            return cachedLookup.Value;
        }

        static string StripArity(string name)
        {
            int tick = name.IndexOf('`');
            return tick > 0 ? name.Substring(0, tick) : name;
        }

        [Test]
        public void BacktickedNamesAndPathsExist()
        {
            var (types, namespaces) = GetLookup();
            var assetFiles = new HashSet<string>(
                Directory.GetFiles(Path.Combine(Root, "Assets"), "*", SearchOption.AllDirectories).Select(Path.GetFileName),
                StringComparer.Ordinal);

            var missing = new List<string>();
            foreach (var file in DocFiles())
            {
                string rel = file.Substring(Root.Length + 1);
                string body = Frontmatter.Replace(File.ReadAllText(file), string.Empty);
                foreach (Match m in Backticked.Matches(body))
                {
                    string token = Regex.Replace(m.Groups[1].Value.Trim(), @"(<[^>]*>|\(\))$", "");
                    if (Ignore.Contains(token)) continue;

                    if (RepoPath.IsMatch(token))
                    {
                        string path = Path.Combine(Root, token);
                        if (!File.Exists(path) && !Directory.Exists(path)) missing.Add($"{rel}: path {token}");
                    }
                    else if (BareSourceFile.IsMatch(token))
                    {
                        if (!assetFiles.Contains(token)) missing.Add($"{rel}: file {token}");
                    }
                    else if (Identifier.IsMatch(token) && !Resolves(token, types, namespaces))
                    {
                        missing.Add($"{rel}: {token}");
                    }
                }
            }

            Assert.IsEmpty(missing,
                "Docs name code or files that do not exist. Fix the doc after a rename, or, if the word " +
                "is not code, drop its backticks or add it to Ignore:\n" + string.Join("\n", missing));
        }

        // Accepts a namespace, a type, Type.Member, Outer.NestedType.Member, or Namespace.Type.Member.
        static bool Resolves(string token, Dictionary<string, List<Type>> types, HashSet<string> namespaces)
        {
            if (namespaces.Contains(token)) return true;
            var parts = token.Split('.');
            if (parts.Length == 1) return types.ContainsKey(token);

            // Namespace-qualified type, e.g. Fbt.Core.Simulation or System.Numerics.Vector2.
            string ns = string.Join(".", parts.Take(parts.Length - 1));
            if (types.TryGetValue(parts[parts.Length - 1], out var byName) && byName.Any(t => t.Namespace == ns))
                return true;

            if (parts.Length == 2)
            {
                // Nested type (e.g. VfxPlayer.Effect) or Type.Member (e.g. Simulation.TickRate).
                if (types.TryGetValue(parts[1], out var nestedTypes)
                    && nestedTypes.Any(t => t.DeclaringType != null && StripArity(t.DeclaringType.Name) == parts[0]))
                    return true;

                return types.TryGetValue(parts[0], out var owners)
                       && owners.Any(t => t.GetMember(parts[1], AnyMember).Length > 0);
            }

            if (parts.Length == 3)
            {
                // OuterType.NestedType.Member, e.g. VfxPlayer.Effect.BindClock.
                if (types.TryGetValue(parts[1], out var nested)
                    && nested.Any(t => t.DeclaringType != null
                                       && StripArity(t.DeclaringType.Name) == parts[0]
                                       && t.GetMember(parts[2], AnyMember).Length > 0))
                    return true;
            }

            // Namespace.Type.Member (2+ namespace segments or 1 namespace segment).
            string memberNs = string.Join(".", parts.Take(parts.Length - 2));
            return types.TryGetValue(parts[parts.Length - 2], out var nsOwners)
                   && nsOwners.Any(t => t.Namespace == memberNs && t.GetMember(parts[parts.Length - 1], AnyMember).Length > 0);
        }

        [Test]
        public void Resolver_RejectsMissingNames()
        {
            var types = new Dictionary<string, List<Type>>(StringComparer.Ordinal)
            {
                ["Simulation"] = new List<Type> { typeof(Simulation) },
                ["VfxPlayer"] = new List<Type> { typeof(VfxPlayer) },
                ["Effect"] = new List<Type> { typeof(VfxPlayer.Effect) },
            };
            var namespaces = new HashSet<string>(StringComparer.Ordinal) { "Fbt.Core", "Fbt.View" };

            Assert.IsTrue(Resolves("Simulation.TickRate", types, namespaces));
            Assert.IsTrue(Resolves("Fbt.Core", types, namespaces));
            Assert.IsTrue(Resolves("VfxPlayer.Effect", types, namespaces));
            Assert.IsTrue(Resolves("VfxPlayer.Effect.BindClock", types, namespaces));
            Assert.IsTrue(Resolves("Fbt.Core.Simulation.TickRate", types, namespaces));
            Assert.IsFalse(Resolves("Simulation.NoSuchMember", types, namespaces));
            Assert.IsFalse(Resolves("VfxPlayer.Effect.NoSuchMember", types, namespaces));
            Assert.IsFalse(Resolves("NoSuchType", types, namespaces));
        }

        [Test]
        public void ApiIndex_IsUpToDate()
        {
            var expected = ApiIndexGenerator.Build().Replace("\r\n", "\n");
            var path = Path.Combine(Root, "docs", "API_INDEX.md");
            Assert.IsTrue(File.Exists(path), "docs/API_INDEX.md is missing. Run menu: Fbt/Docs/Regenerate API Index.");

            var actual = File.ReadAllText(path).Replace("\r\n", "\n");
            Assert.AreEqual(expected, actual, "docs/API_INDEX.md is stale. Run menu: Fbt/Docs/Regenerate API Index.");
        }
    }
}
