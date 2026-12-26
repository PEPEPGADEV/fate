using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Fbt.Core;
using Fbt.Tools;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.View.Tests
{
    // The docs are the memory of future agent sessions. This keeps them honest: every
    // backticked type, member, namespace, filename or repo path they name must exist in the code,
    // rule/status budgets must stay below Antigravity's truncation cliff, and shared Core code
    // must not accumulate new hero-specific couplings or unchecked God-files.
    [Category("AssetAudit")]
    public class DocsFreshnessTests
    {
        // URP inspector setting, Unity magic messages, test runner modes, and WC3 JASS/MDX/skill tokens not in the C# type allowlist.
        static readonly HashSet<string> Ignore = new HashSet<string>(StringComparer.Ordinal)
        {
            "Depth", "LateUpdate", "Awake", "EditMode", "PlayMode",
            "N", "Sequences", "TimeScale", "IsStageCameraActive",
            "SetUnitAnimationByIndex", "SetUnitAnimation", "SetUnitTimeScale", "SetUnitScale", "BlzSetSpecialEffectScale",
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

        // Antigravity truncates any rule file past 24,000 bytes after expanding @[label](path) includes.
        // Enforce byte budgets (never line counts, which incentivize unreadable single-line walls).
        const int MaxExpandedAgentsRuleBytes = 16000;
        const int MaxExpandedLayerRuleBytes = 8000;
        const int MaxStatusBytes = 6500;
        const int MaxArchitectureBytes = 36000;
        const int MaxDecisionsBytes = 120000;
        // Emergency safety brake against runaway God-files; prefer cohesive classes over artificial partials.
        const int DefaultMaxSourceLines = 2400;
        // Ratchet on legacy partial class UnitViews files: new hero views must go in standalone Assets/Fbt/View/Heroes/<Hero>/.
        const int MaxUnitViewsPartialFiles = 93;

        // Shared Fbt.Core files (outside Loadouts*/Talents*/Items*/ModifierTypes) must have ZERO hero references.
        // Use virtual hooks on Ability/Modifier or narrow I* role interfaces instead.
        static readonly Dictionary<string, int> LegacySharedCoreHeroRefCaps = new Dictionary<string, int>(StringComparer.Ordinal);

        // Shared View/HUD files (HeroPanel*, GameHud*, UnitBars*, FollowCamera*, PlayerInput*) must not add new
        // concrete hero references. Legacy entries below are a ratchet: drive them down to 0 when touching those files.
        static readonly string[] SharedViewFilePrefixes = { "HeroPanel", "GameHud", "UnitBars", "FollowCamera", "PlayerInput" };
        static readonly Dictionary<string, int> LegacySharedViewHeroRefCaps = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Assets/Fbt/View/FollowCamera.cs"] = 6,
            ["Assets/Fbt/View/HeroPanel.MasterAndTooltips.cs"] = 4,
            ["Assets/Fbt/View/PlayerInput.cs"] = 7,
            ["Assets/Fbt/View/PlayerInput.Overlays.cs"] = 4,
        };

        static readonly Regex Frontmatter = new Regex(@"\A---\r?\n[\s\S]*?\r?\n---\r?\n", RegexOptions.Compiled);
        static readonly Regex Backticked = new Regex("`([^`\\n]+)`", RegexOptions.Compiled);
        static readonly Regex Identifier = new Regex(@"^[A-Z][A-Za-z0-9_]*(\.[A-Z][A-Za-z0-9_]*)*$", RegexOptions.Compiled);
        static readonly Regex RepoPath = new Regex(@"^(Assets|Packages|ProjectSettings|docs|\.agents)/[^*{}<>\s]+$", RegexOptions.Compiled);
        static readonly Regex BareSourceFile = new Regex(@"^[A-Za-z0-9_.]+\.(cs|shader|hlsl|uss|uxml|asmdef)$", RegexOptions.Compiled);
        static readonly Regex RuleInclude = new Regex(@"@\[[^\]]*\]\(([^)]+)\)", RegexOptions.Compiled);
        static readonly Regex TypeDeclaration = new Regex(@"\b(?:class|struct|enum|interface)\s+([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);
        static readonly Regex CodeWord = new Regex(@"\b([A-Z][A-Za-z0-9_]*)\b", RegexOptions.Compiled);
        static readonly Regex ModifierRegistryCall = new Regex(@"\bRegister<\w+>\s*\(\s*\)", RegexOptions.Compiled);

        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

        static (Dictionary<string, List<Type>> Types, HashSet<string> Namespaces)? cachedLookup;

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static IEnumerable<string> DocFiles()
        {
            yield return Path.Combine(Root, "AGENTS.md");
            var readme = Path.Combine(Root, "README.md");
            if (File.Exists(readme)) yield return readme;
            foreach (var dir in new[] { "docs", Path.Combine(".agents", "rules"), Path.Combine(".agents", "skills") })
            {
                var full = Path.Combine(Root, dir);
                if (!Directory.Exists(full)) continue;
                foreach (var f in Directory.GetFiles(full, "*.md", SearchOption.AllDirectories))
                {
                    if (string.Equals(Path.GetFileName(f), "API_INDEX.md", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (RelPath(f).StartsWith("docs/archive/", StringComparison.OrdinalIgnoreCase))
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

        [Test]
        public void RuleAndStatusBudgets_StayWithinLimits()
        {
            var agentsPath = Path.Combine(Root, "AGENTS.md");
            string agentsRaw = File.ReadAllText(agentsPath);
            int agentsExpandedBytes = Encoding.UTF8.GetByteCount(ExpandRuleIncludes(agentsPath, agentsRaw));

            foreach (Match inc in RuleInclude.Matches(StripBackticks(agentsRaw)))
            {
                string target = inc.Groups[1].Value;
                Assert.IsFalse(target.IndexOf("STATUS.md", StringComparison.OrdinalIgnoreCase) >= 0,
                    "AGENTS.md must not @[...](docs/STATUS.md) inline: expanding STATUS.md pushes AGENTS.md past Antigravity's 24 KB rule limit and truncates instructions.");
            }
            Assert.LessOrEqual(agentsExpandedBytes, MaxExpandedAgentsRuleBytes,
                $"AGENTS.md expanded size ({agentsExpandedBytes} B) exceeds {MaxExpandedAgentsRuleBytes} B safety cap (Antigravity truncates past 24,000 B).");

            var statusPath = Path.Combine(Root, "docs", "STATUS.md");
            int statusBytes = Encoding.UTF8.GetByteCount(File.ReadAllText(statusPath));
            Assert.LessOrEqual(statusBytes, MaxStatusBytes,
                $"docs/STATUS.md is {statusBytes} B (max {MaxStatusBytes} B). Keep STATUS.md a compact snapshot.");

            var archPath = Path.Combine(Root, "docs", "ARCHITECTURE.md");
            if (File.Exists(archPath))
            {
                int archBytes = Encoding.UTF8.GetByteCount(File.ReadAllText(archPath));
                Assert.LessOrEqual(archBytes, MaxArchitectureBytes,
                    $"docs/ARCHITECTURE.md is {archBytes} B (max {MaxArchitectureBytes} B). Keep ARCHITECTURE.md a compact system map.");
            }

            var decisionsPath = Path.Combine(Root, "docs", "DECISIONS.md");
            if (File.Exists(decisionsPath))
            {
                int decisionsBytes = Encoding.UTF8.GetByteCount(File.ReadAllText(decisionsPath));
                Assert.LessOrEqual(decisionsBytes, MaxDecisionsBytes,
                    $"docs/DECISIONS.md is {decisionsBytes} B (max {MaxDecisionsBytes} B). Keep DECISIONS.md to systemic architectural trade-offs only and archive old per-hero/session logs under docs/archive/.");
            }

            var rulesDir = Path.Combine(Root, ".agents", "rules");
            if (Directory.Exists(rulesDir))
            {
                var violations = new List<string>();
                foreach (var rulePath in Directory.GetFiles(rulesDir, "*.md", SearchOption.AllDirectories))
                {
                    string rel = RelPath(rulePath);
                    int bytes = Encoding.UTF8.GetByteCount(ExpandRuleIncludes(rulePath, File.ReadAllText(rulePath)));
                    if (bytes > MaxExpandedLayerRuleBytes)
                        violations.Add($"{rel}: {bytes} B expanded (max {MaxExpandedLayerRuleBytes} B)");
                }
                Assert.IsEmpty(violations,
                    "Layer rule files in .agents/rules/ exceeded their byte budget:\n" + string.Join("\n", violations));
            }
        }

        [Test]
        public void SourceFiles_StayWithinLineLimit()
        {
            var fbtRoot = Path.Combine(Root, "Assets", "Fbt");
            var testsPrefix = "Assets/Fbt/Tests/";
            var violations = new List<string>();

            foreach (var file in Directory.GetFiles(fbtRoot, "*.cs", SearchOption.AllDirectories))
            {
                string rel = RelPath(file);
                if (rel.StartsWith(testsPrefix, StringComparison.Ordinal)) continue;

                int lines = File.ReadAllLines(file).Length;
                if (lines > DefaultMaxSourceLines)
                    violations.Add($"{rel}: {lines} lines (cap {DefaultMaxSourceLines})");
            }

            Assert.IsEmpty(violations,
                "Non-test C# files exceeded the emergency line cap. Split by responsibility into cohesive classes — " +
                "never via artificial partial splits, single-line cramming, or dumping into another hero's file:\n" +
                string.Join("\n", violations));
        }

        [Test]
        public void UnitViews_PartialFileCount_DoesNotGrow()
        {
            var viewDir = Path.Combine(Root, "Assets", "Fbt", "View");
            if (!Directory.Exists(viewDir)) return;
            int count = Directory.GetFiles(viewDir, "UnitViews*.cs", SearchOption.TopDirectoryOnly).Length;
            Assert.LessOrEqual(count, MaxUnitViewsPartialFiles,
                $"Assets/Fbt/View/ has {count} UnitViews*.cs files (ratchet cap {MaxUnitViewsPartialFiles}). " +
                "Put new hero views in standalone classes under Assets/Fbt/View/Heroes/<Hero>/ implementing UnitViews.IUnitLoadoutView.");
        }

        [Test]
        public void AbilityRolesInterfaces_AllHaveImplementations()
        {
            var rolesPath = Path.Combine(Root, "Assets", "Fbt", "Core", "AbilityRoles.cs");
            if (!File.Exists(rolesPath)) return;

            var coreAsm = typeof(Ability).Assembly;
            Type[] allCoreTypes;
            try { allCoreTypes = coreAsm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { allCoreTypes = ex.Types.Where(t => t != null).ToArray(); }

            var concreteTypes = allCoreTypes.Where(t => !t.IsInterface && !t.IsAbstract).ToArray();
            var ifaceByName = allCoreTypes
                .Where(t => t.IsInterface && t.DeclaringType == null)
                .ToDictionary(t => t.Name, t => t, StringComparer.Ordinal);

            string stripped = StripCommentsAndStrings(File.ReadAllText(rolesPath));
            var dead = new List<string>();
            foreach (Match m in TypeDeclaration.Matches(stripped))
            {
                string name = m.Groups[1].Value;
                if (!ifaceByName.TryGetValue(name, out var iface)) continue;
                bool hasImpl = concreteTypes.Any(c => iface.IsAssignableFrom(c));
                if (!hasImpl)
                    dead.Add(name);
            }

            Assert.IsEmpty(dead,
                "AbilityRoles.cs contains role interfaces with zero implementations in Fbt.Core. " +
                "Remove dead interfaces and all their unreachable Core/View plumbing when retiring a mechanic:\n" +
                string.Join("\n", dead));
        }

        [Test]
        public void CoreSharedFiles_DoNotReferenceSpecificHeroes()
        {
            var coreDir = Path.Combine(Root, "Assets", "Fbt", "Core");
            var heroesDir = Path.Combine(coreDir, "Heroes");
            if (!Directory.Exists(heroesDir)) return;

            var (heroPrefixes, heroTypes, loadoutHeroRef) = CollectHeroSymbols(coreDir, heroesDir);

            // 1. Zero cross-hero coupling inside Assets/Fbt/Core/Heroes/*.cs.
            var crossHeroViolations = new List<string>();
            foreach (var file in Directory.GetFiles(heroesDir, "*.cs", SearchOption.AllDirectories))
            {
                string rel = RelPath(file);
                string owner = ResolveHeroOwnerFromPath(file, heroesDir, heroPrefixes);
                if (string.IsNullOrEmpty(owner)) continue;

                var lines = StripCommentsAndStringsKeepLines(File.ReadAllText(file));
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in CodeWord.Matches(lines[i]))
                    {
                        string tok = m.Groups[1].Value;
                        if (heroTypes.TryGetValue(tok, out string tokOwner) && tokOwner != owner)
                            crossHeroViolations.Add($"{rel}:{i + 1} ({owner}) references {tok} ({tokOwner})");
                    }
                    foreach (Match m in loadoutHeroRef.Matches(lines[i]))
                    {
                        string refOwner = m.Groups[1].Value;
                        if (refOwner != owner)
                            crossHeroViolations.Add($"{rel}:{i + 1} ({owner}) references Loadouts.{refOwner}");
                    }
                }
            }
            Assert.IsEmpty(crossHeroViolations,
                "Hero files in Assets/Fbt/Core/Heroes/ must not directly couple to another hero's types or Loadouts key. " +
                "Use virtual hooks on Ability/Modifier, shared status modifiers in Core, or narrow I* role interfaces:\n" +
                string.Join("\n", crossHeroViolations));

            // 2. Shared Fbt.Core files outside Loadouts*/Talents*/Items*/ModifierTypes must not add concrete hero references.
            var sharedViolations = new List<string>();
            foreach (var file in Directory.GetFiles(coreDir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.StartsWith(heroesDir, StringComparison.OrdinalIgnoreCase)) continue;
                string rel = RelPath(file);
                string fileName = Path.GetFileName(file);
                if (IsCoreHeroRegistryFile(rel, fileName))
                    continue;

                bool isModifierFile = rel.StartsWith("Assets/Fbt/Core/Modifier", StringComparison.Ordinal) && fileName.EndsWith(".cs", StringComparison.Ordinal);
                var hits = FindHeroReferences(file, heroTypes, loadoutHeroRef, skipModifierRegistryCalls: isModifierFile);

                int cap = LegacySharedCoreHeroRefCaps.TryGetValue(rel, out int legacyCap) ? legacyCap : 0;
                if (hits.Count > cap)
                    sharedViolations.Add($"{rel}: {hits.Count} hero ref(s) > cap {cap} [{string.Join(", ", hits)}]");
            }
            Assert.IsEmpty(sharedViolations,
                "Shared Fbt.Core files added direct references to concrete heroes. " +
                "Use a mechanic-named virtual hook on Ability/Modifier or a narrow I* role interface instead:\n" +
                string.Join("\n", sharedViolations));
        }

        [Test]
        public void ViewSharedFiles_DoNotAddSpecificHeroReferences()
        {
            var coreDir = Path.Combine(Root, "Assets", "Fbt", "Core");
            var heroesDir = Path.Combine(coreDir, "Heroes");
            var viewDir = Path.Combine(Root, "Assets", "Fbt", "View");
            if (!Directory.Exists(heroesDir) || !Directory.Exists(viewDir)) return;

            var (_, heroTypes, loadoutHeroRef) = CollectHeroSymbols(coreDir, heroesDir);
            var violations = new List<string>();
            foreach (var file in Directory.GetFiles(viewDir, "*.cs", SearchOption.TopDirectoryOnly))
            {
                string fileName = Path.GetFileName(file);
                if (!IsSharedViewFile(fileName)) continue;

                string rel = RelPath(file);
                var hits = FindHeroReferences(file, heroTypes, loadoutHeroRef, skipModifierRegistryCalls: false);
                int cap = LegacySharedViewHeroRefCaps.TryGetValue(rel, out int legacyCap) ? legacyCap : 0;
                if (hits.Count > cap)
                    violations.Add($"{rel}: {hits.Count} hero ref(s) > cap {cap} [{string.Join(", ", hits)}]");
            }

            Assert.IsEmpty(violations,
                "Shared View/HUD files (HeroPanel/GameHud/UnitBars/FollowCamera/PlayerInput) added direct concrete hero references. " +
                "Use Ability/AbilityVisual/IUnitLoadoutView hooks or narrow I* role interfaces instead:\n" +
                string.Join("\n", violations));
        }

        static (string[] HeroPrefixes, Dictionary<string, string> HeroTypes, Regex LoadoutHeroRef) CollectHeroSymbols(string coreDir, string heroesDir)
        {
            var heroPrefixes = Loadouts.PlayableHeroes
                .Concat(Loadouts.SandboxHeroes)
                .Distinct(StringComparer.Ordinal)
                .Select(SnakeToPascal)
                .OrderByDescending(s => s.Length)
                .ToArray();
            var sharedTypes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.GetFiles(coreDir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.StartsWith(heroesDir, StringComparison.OrdinalIgnoreCase)) continue;
                string stripped = StripCommentsAndStrings(File.ReadAllText(file));
                foreach (Match m in TypeDeclaration.Matches(stripped))
                    sharedTypes.Add(m.Groups[1].Value);
            }

            var coreAsm = typeof(Ability).Assembly;
            Type[] allCoreTypes;
            try { allCoreTypes = coreAsm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { allCoreTypes = ex.Types.Where(t => t != null).ToArray(); }
            var topLevelCoreTypes = new HashSet<string>(
                allCoreTypes.Where(t => t.DeclaringType == null).Select(t => StripArity(t.Name)),
                StringComparer.Ordinal);

            var heroTypes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in Directory.GetFiles(heroesDir, "*.cs", SearchOption.AllDirectories))
            {
                string fileOwner = ResolveHeroOwnerFromPath(file, heroesDir, heroPrefixes);
                string stripped = StripCommentsAndStrings(File.ReadAllText(file));
                foreach (Match m in TypeDeclaration.Matches(stripped))
                {
                    string typeName = m.Groups[1].Value;
                    if (!topLevelCoreTypes.Contains(typeName) || sharedTypes.Contains(typeName))
                        continue;
                    string typeOwner = ResolveHeroOwner(typeName, heroPrefixes);
                    if (string.IsNullOrEmpty(typeOwner))
                        typeOwner = fileOwner;
                    if (!string.IsNullOrEmpty(typeOwner))
                        heroTypes[typeName] = typeOwner;
                }
            }

            var loadoutHeroRef = new Regex(@"\bLoadouts\.(" + string.Join("|", heroPrefixes.Select(Regex.Escape)) + @")\b", RegexOptions.Compiled);
            return (heroPrefixes, heroTypes, loadoutHeroRef);
        }

        static List<string> FindHeroReferences(string file, Dictionary<string, string> heroTypes, Regex loadoutHeroRef, bool skipModifierRegistryCalls)
        {
            var lines = StripCommentsAndStringsKeepLines(File.ReadAllText(file));
            var hits = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (skipModifierRegistryCalls && ModifierRegistryCall.IsMatch(line)) continue;

                var lineRefs = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match m in CodeWord.Matches(line))
                {
                    string tok = m.Groups[1].Value;
                    if (heroTypes.ContainsKey(tok) && lineRefs.Add(tok))
                        hits.Add($"{tok}@L{i + 1}");
                }
                foreach (Match m in loadoutHeroRef.Matches(line))
                {
                    string refToken = "Loadouts." + m.Groups[1].Value;
                    if (lineRefs.Add(refToken))
                        hits.Add($"{refToken}@L{i + 1}");
                }
            }
            return hits;
        }

        static bool IsSharedViewFile(string fileName)
        {
            for (int i = 0; i < SharedViewFilePrefixes.Length; i++)
            {
                string prefix = SharedViewFilePrefixes[i];
                if (fileName.Equals(prefix + ".cs", StringComparison.Ordinal)
                    || fileName.StartsWith(prefix + ".", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        static bool IsCoreHeroRegistryFile(string relPath, string fileName) =>
            (relPath.StartsWith("Assets/Fbt/Core/Loadouts", StringComparison.Ordinal) && fileName.EndsWith(".cs", StringComparison.Ordinal))
            || (relPath.StartsWith("Assets/Fbt/Core/Match/Talents", StringComparison.Ordinal) && fileName.EndsWith(".cs", StringComparison.Ordinal))
            || (relPath.StartsWith("Assets/Fbt/Core/Match/Items", StringComparison.Ordinal) && fileName.EndsWith(".cs", StringComparison.Ordinal));

        static string ExpandRuleIncludes(string filePath, string rawText)
        {
            string dir = Path.GetDirectoryName(filePath) ?? Root;
            string withoutCodeSpans = StripBackticks(rawText);
            var sb = new StringBuilder(rawText.Length + 1024);
            int last = 0;
            foreach (Match m in RuleInclude.Matches(withoutCodeSpans))
            {
                sb.Append(rawText, last, m.Index - last);
                string includePath = Path.GetFullPath(Path.Combine(dir, m.Groups[1].Value));
                if (File.Exists(includePath))
                    sb.Append(File.ReadAllText(includePath));
                else
                    sb.Append(m.Value);
                last = m.Index + m.Length;
            }
            sb.Append(rawText, last, rawText.Length - last);
            return sb.ToString();
        }

        static string StripBackticks(string s) =>
            Backticked.Replace(s, m => new string(' ', m.Length));

        static string RelPath(string fullPath) =>
            fullPath.Substring(Root.Length + 1).Replace('\\', '/');

        static string SnakeToPascal(string snake) =>
            string.Concat(snake.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => char.ToUpperInvariant(part[0]) + part.Substring(1)));

        static string ResolveHeroOwner(string fileStem, string[] heroPrefixes)
        {
            for (int i = 0; i < heroPrefixes.Length; i++)
                if (fileStem.StartsWith(heroPrefixes[i], StringComparison.Ordinal))
                    return heroPrefixes[i];
            return string.Empty;
        }

        static string ResolveHeroOwnerFromPath(string filePath, string heroesDir, string[] heroPrefixes)
        {
            string rel = filePath.Substring(heroesDir.Length + 1).Replace('\\', '/');
            int slash = rel.IndexOf('/');
            if (slash > 0)
            {
                string folderOwner = ResolveHeroOwner(rel.Substring(0, slash), heroPrefixes);
                if (!string.IsNullOrEmpty(folderOwner))
                    return folderOwner;
            }
            return ResolveHeroOwner(Path.GetFileNameWithoutExtension(filePath), heroPrefixes);
        }

        static string StripCommentsAndStrings(string code) =>
            string.Join("\n", StripCommentsAndStringsKeepLines(code));

        static string[] StripCommentsAndStringsKeepLines(string code)
        {
            var sb = new StringBuilder(code.Length);
            bool inLineComment = false, inBlockComment = false, inString = false, inVerbatim = false, inChar = false;
            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') { inLineComment = false; sb.Append('\n'); }
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; continue; }
                    if (c == '\n') sb.Append('\n');
                    continue;
                }
                if (inVerbatim)
                {
                    if (c == '"' && next == '"') { i++; continue; }
                    if (c == '"') { inVerbatim = false; continue; }
                    if (c == '\n') sb.Append('\n');
                    continue;
                }
                if (inString)
                {
                    if (c == '\\' && next != '\0') { i++; continue; }
                    if (c == '"') inString = false;
                    if (c == '\n') sb.Append('\n');
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\' && next != '\0') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '@' && next == '"') { inVerbatim = true; i++; sb.Append(' '); continue; }
                if (c == '"') { inString = true; sb.Append(' '); continue; }
                if (c == '\'') { inChar = true; sb.Append(' '); continue; }
                sb.Append(c);
            }
            return sb.ToString().Replace("\r\n", "\n").Split('\n');
        }
    }
}
