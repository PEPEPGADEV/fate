using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.Core.Tests
{
    // The docs are the memory of future agent sessions. This keeps them honest: every
    // backticked type, member, namespace or repo path they name must exist in the code.
    public class DocsFreshnessTests
    {
        // Backticked words that look like code names but are not loaded types.
        static readonly HashSet<string> Ignore = new HashSet<string>();

        static readonly Regex Backticked = new Regex("`([^`\\n]+)`");
        static readonly Regex Identifier = new Regex(@"^[A-Z][A-Za-z0-9_]*(\.[A-Z][A-Za-z0-9_]*)*$");
        static readonly Regex RepoPath = new Regex(@"^(Assets|Packages|ProjectSettings|docs|\.agents)/[^*{}<>\s]+$");

        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static IEnumerable<string> DocFiles()
        {
            yield return Path.Combine(Root, "AGENTS.md");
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

        [Test]
        public void BacktickedNamesAndPathsExist()
        {
            var types = new Dictionary<string, List<Type>>();
            var namespaces = new HashSet<string>();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.IsDynamic) continue;
                Type[] all;
                try { all = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { all = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in all)
                {
                    string name = t.Name;
                    int tick = name.IndexOf('`');
                    if (tick > 0) name = name.Substring(0, tick);
                    if (!types.TryGetValue(name, out var list)) types[name] = list = new List<Type>();
                    list.Add(t);
                    if (t.Namespace != null) namespaces.Add(t.Namespace);
                }
            }

            var missing = new List<string>();
            foreach (var file in DocFiles())
            {
                string rel = file.Substring(Root.Length + 1);
                foreach (Match m in Backticked.Matches(File.ReadAllText(file)))
                {
                    string token = Regex.Replace(m.Groups[1].Value.Trim(), @"(<[^>]*>|\(\))$", "");
                    if (Ignore.Contains(token)) continue;

                    if (RepoPath.IsMatch(token))
                    {
                        string path = Path.Combine(Root, token);
                        if (!File.Exists(path) && !Directory.Exists(path)) missing.Add($"{rel}: path {token}");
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

        // Accepts a namespace, a type, or Type.Member (one level, members of any visibility).
        static bool Resolves(string token, Dictionary<string, List<Type>> types, HashSet<string> namespaces)
        {
            if (namespaces.Contains(token)) return true;
            var parts = token.Split('.');
            if (parts.Length == 1) return types.ContainsKey(token);

            // Namespace-qualified type, e.g. Fbt.Core.Simulation.
            string ns = string.Join(".", parts.Take(parts.Length - 1));
            if (types.TryGetValue(parts[parts.Length - 1], out var byName) && byName.Any(t => t.Namespace == ns))
                return true;

            // Type.Member, e.g. Simulation.TickRate.
            return parts.Length == 2
                   && types.TryGetValue(parts[0], out var owners)
                   && owners.Any(t => t.GetMember(parts[1], AnyMember).Length > 0);
        }

        [Test]
        public void Resolver_RejectsMissingNames()
        {
            var types = new Dictionary<string, List<Type>> { ["Simulation"] = new List<Type> { typeof(Simulation) } };
            var namespaces = new HashSet<string> { "Fbt.Core" };

            Assert.IsTrue(Resolves("Simulation.TickRate", types, namespaces));
            Assert.IsTrue(Resolves("Fbt.Core", types, namespaces));
            Assert.IsFalse(Resolves("Simulation.NoSuchMember", types, namespaces));
            Assert.IsFalse(Resolves("NoSuchType", types, namespaces));
        }

        [Test]
        public void ApiIndex_IsUpToDate()
        {
            var genType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("Fbt.Tools.ApiIndexGenerator"))
                .FirstOrDefault(t => t != null);
            Assert.IsNotNull(genType, "Fbt.Tools.ApiIndexGenerator assembly is not loaded.");

            var buildMethod = genType.GetMethod("Build", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(buildMethod, "ApiIndexGenerator.Build() method not found.");

            var expected = ((string)buildMethod.Invoke(null, null)).Replace("\r\n", "\n");
            var path = Path.Combine(Root, "docs", "API_INDEX.md");
            Assert.IsTrue(File.Exists(path), "docs/API_INDEX.md is missing. Run menu: Fbt/Docs/Regenerate API Index.");

            var actual = File.ReadAllText(path).Replace("\r\n", "\n");
            Assert.AreEqual(expected, actual, "docs/API_INDEX.md is stale. Run menu: Fbt/Docs/Regenerate API Index.");
        }
    }
}
