using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    public static class ApiIndexGenerator
    {
        struct TypeSpec
        {
            public string Assembly;
            public string Lookup;
            public string Display;
            public bool IncludeInternal;
            public bool IncludeExtensionHooks;
            public bool ExcludeHeroPrefixedInternals;
        }

        static readonly TypeSpec[] Specs =
        {
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "Simulation", Display = "Simulation", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "Unit", Display = "Unit", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "Ability", Display = "Ability", IncludeExtensionHooks = true },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "StandControllerAbility", Display = "StandControllerAbility", IncludeExtensionHooks = true },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "ChargePool", Display = "ChargePool", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "Modifier", Display = "Modifier", IncludeExtensionHooks = true },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "TremorModifier", Display = "TremorModifier" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "MangModifier", Display = "MangModifier" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "BurnModifier", Display = "BurnModifier" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "BurnParams", Display = "BurnParams" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "TremorParams", Display = "TremorParams" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "StatusEffects", Display = "StatusEffects" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "CastRef", Display = "CastRef" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "ClashOutcome", Display = "ClashOutcome" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "ClashInfo", Display = "ClashInfo" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "TremorBurstPart", Display = "TremorBurstPart" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "RhythmScaleState", Display = "RhythmScaleState" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "DashParams", Display = "DashParams" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "DashState", Display = "DashState" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "DashTerrainMode", Display = "DashTerrainMode" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "DashEnd", Display = "DashEnd" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "SimEvent", Display = "SimEvent" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "SimEventKind", Display = "SimEventKind" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "MapNavGrid", Display = "MapNavGrid" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "BuildingRiftGeometry", Display = "BuildingRiftGeometry" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "NavPathfinder", Display = "NavPathfinder" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "Loadouts", Display = "Loadouts" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "HeroData", Display = "HeroData" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "ItemCatalog", Display = "ItemCatalog" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "TalentCatalog", Display = "TalentCatalog" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "RoundState", Display = "RoundState" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "BlackMarketState", Display = "BlackMarketState" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "TrainingDummyState", Display = "TrainingDummyState" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "Order", Display = "Order" },
            new TypeSpec { Assembly = "Fbt.Core", Lookup = "ClientOrderQueue", Display = "ClientOrderQueue" },
            new TypeSpec { Assembly = "Fbt.Net", Lookup = "GameNet", Display = "GameNet" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "WorldScale", Display = "WorldScale" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "ViewRuntimeUtils", Display = "ViewRuntimeUtils", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "HudAssets", Display = "HudAssets", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "HudFormat", Display = "HudFormat", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "IHudModal", Display = "IHudModal", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "RasterEmblemCompositor", Display = "RasterEmblemCompositor", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "MeshClusterUtils", Display = "MeshClusterUtils", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "DescriptionBlocks", Display = "DescriptionBlocks", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "BaseZoneView", Display = "BaseZoneView", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "VfxPlayer", Display = "VfxPlayer" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "VfxPlayer+Effect", Display = "VfxPlayer.Effect" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "VfxLibrary", Display = "VfxLibrary", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "FollowCamera", Display = "FollowCamera" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "UnitViews", Display = "UnitViews", IncludeInternal = true, ExcludeHeroPrefixedInternals = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "PredictedEventFilter", Display = "PredictedEventFilter", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "HudChrome", Display = "HudChrome", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "HudModifiers", Display = "HudModifiers", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "MapWorld", Display = "MapWorld" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "MapSky", Display = "MapSky" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "FuyukiWinterTheme", Display = "FuyukiWinterTheme" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "GameSettings", Display = "GameSettings" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "AbilityVisual", Display = "AbilityVisual" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "HeroVisual", Display = "HeroVisual" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "ItemVisual", Display = "ItemVisual" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "FogOfWarView", Display = "FogOfWarView" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "ViewClock", Display = "ViewClock" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "ScoreboardPanel", Display = "ScoreboardPanel" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "HudMinimap", Display = "HudMinimap" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "UnitBars", Display = "UnitBars" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "DuelTopBar", Display = "DuelTopBar" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "MatchMenu", Display = "MatchMenu" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "PlayerInput", Display = "PlayerInput" },
            new TypeSpec { Assembly = "Fbt.View", Lookup = "GameCursor", Display = "GameCursor" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "ParticleSystem", Display = "ParticleSystem" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "ParticleSystemDefinition", Display = "ParticleSystemDefinition" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "Functions", Display = "Functions" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "PMath", Display = "PMath", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "MdxDefinition", Display = "MdxDefinition" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "MdxInstance", Display = "MdxInstance" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "MdxPath", Display = "MdxPath" },
            new TypeSpec { Assembly = "Fbt.Vfx", Lookup = "Wc3Common", Display = "Wc3Common", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.Tools", Lookup = "FuyukiDistrictUtils", Display = "FuyukiDistrictUtils", IncludeInternal = true },
            new TypeSpec { Assembly = "Fbt.Tools", Lookup = "FuyukiMeshGen", Display = "FuyukiMeshGen", IncludeInternal = true },
        };

        static readonly Dictionary<Type, string> Aliases = new Dictionary<Type, string>
        {
            { typeof(void), "void" },
            { typeof(bool), "bool" },
            { typeof(byte), "byte" },
            { typeof(sbyte), "sbyte" },
            { typeof(short), "short" },
            { typeof(ushort), "ushort" },
            { typeof(int), "int" },
            { typeof(uint), "uint" },
            { typeof(long), "long" },
            { typeof(ulong), "ulong" },
            { typeof(float), "float" },
            { typeof(double), "double" },
            { typeof(decimal), "decimal" },
            { typeof(string), "string" },
            { typeof(object), "object" },
            { typeof(char), "char" },
        };

        [MenuItem("Fbt/Docs/Regenerate API Index")]
        public static void Regenerate()
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var outPath = Path.Combine(root, "docs", "API_INDEX.md");
            var content = Build();
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, content, new UTF8Encoding(false));
            Debug.Log($"[ApiIndexGenerator] Wrote {outPath} ({content.Split('\n').Length} lines).");
        }

        public static string Build()
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .GroupBy(a => a.GetName().Name, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            var sb = new StringBuilder(24 * 1024);
            sb.Append("# Public API Index\n\n");
            sb.Append("Auto-generated via `Fbt/Docs/Regenerate API Index` (`ApiIndexGenerator.Regenerate`).\n");
            sb.Append("Verified against code by `DocsFreshnessTests.ApiIndex_IsUpToDate`.\n");

            var assemblyOrder = new[] { "Fbt.Core", "Fbt.Net", "Fbt.View", "Fbt.Vfx", "Fbt.Tools" };
            var heroTokens = Fbt.Core.Loadouts.PlayableHeroes
                .Concat(Fbt.Core.Loadouts.SandboxHeroes)
                .Concat(Fbt.Core.Loadouts.PlayableMasters)
                .Distinct(StringComparer.Ordinal)
                .Select(s => string.Concat(s.Split('_').Where(p => p.Length > 0).Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1))))
                .Concat(new[] { "Nanaya", "Satsujinki", "Shiro", "Shin", "Mang", "RendSpace", "SumiE", "Noir", "Dagger", "Zipper", "Stand", "Cigar", "Teteriv", "Squash", "Strashilka" })
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            foreach (var asmName in assemblyOrder)
            {
                if (!assemblies.TryGetValue(asmName, out var asm))
                    throw new InvalidOperationException($"Loaded assembly '{asmName}' not found.");

                sb.Append("\n## ").Append(asmName).Append('\n');
                var types = SafeGetTypes(asm);

                var specsInAsm = Specs
                    .Where(s => s.Assembly == asmName)
                    .OrderBy(s => s.Display, StringComparer.Ordinal);

                foreach (var spec in specsInAsm)
                {
                    var type = ResolveType(types, spec);
                    var lines = CollectMembers(type, spec, heroTokens);

                    sb.Append("\n### ").Append(spec.Display).Append('\n');
                    sb.Append("```csharp\n");
                    if (lines.Count == 0)
                    {
                        sb.Append("// no declared public methods or computed properties\n");
                    }
                    else
                    {
                        foreach (var line in lines)
                            sb.Append(line).Append('\n');
                    }
                    sb.Append("```\n");
                }

                if (asmName == "Fbt.Core")
                {
                    var roleIfaces = types
                        .Where(t => t.IsInterface && t.DeclaringType == null && t.Namespace == "Fbt.Core")
                        .OrderBy(t => t.Name, StringComparer.Ordinal)
                        .ToList();
                    if (roleIfaces.Count > 0)
                    {
                        sb.Append("\n### AbilityRoles (Interfaces)\n```csharp\n");
                        foreach (var iface in roleIfaces)
                            sb.Append(iface.IsPublic ? "public " : "internal ").Append("interface ").Append(iface.Name).Append('\n');
                        sb.Append("```\n");
                    }
                }
            }

            return sb.ToString().Replace("\r\n", "\n");
        }

        static Type[] SafeGetTypes(Assembly asm)
        {
            try { return asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null).ToArray(); }
        }

        static Type ResolveType(Type[] types, TypeSpec spec)
        {
            Type match;
            int plus = spec.Lookup.IndexOf('+');
            if (plus >= 0)
            {
                var outer = spec.Lookup.Substring(0, plus);
                var inner = spec.Lookup.Substring(plus + 1);
                match = types.SingleOrDefault(t =>
                    t.DeclaringType != null &&
                    t.DeclaringType.Name == outer &&
                    t.Name == inner);
            }
            else
            {
                match = types.SingleOrDefault(t =>
                    t.DeclaringType == null &&
                    t.Name == spec.Lookup);
            }

            if (match == null)
                throw new InvalidOperationException($"Type '{spec.Lookup}' not found in assembly '{spec.Assembly}'.");
            return match;
        }

        static List<string> CollectMembers(Type type, TypeSpec spec, string[] heroTokens)
        {
            if (type.IsEnum)
                return new List<string> { string.Join(", ", Enum.GetNames(type)) };

            bool allowInternal = spec.IncludeInternal || (!type.IsPublic && !type.IsNestedPublic);
            bool allowHooks = spec.IncludeExtensionHooks;
            bool skipHeroInternals = spec.ExcludeHeroPrefixedInternals;
            var flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly
                        | ((allowInternal || allowHooks) ? BindingFlags.NonPublic : 0);
            var items = new List<(bool IsStatic, int KindOrder, string Name, int ParamCount, string Text)>();

            bool IsSkippedHeroInternal(string memberName, bool isPublic)
            {
                if (isPublic || !skipHeroInternals) return false;
                for (int i = 0; i < heroTokens.Length; i++)
                    if (memberName.IndexOf(heroTokens[i], StringComparison.Ordinal) >= 0)
                        return true;
                return false;
            }

            static bool MethodVisible(MethodInfo m, bool includeInternal, bool includeHooks, out string accessPrefix)
            {
                accessPrefix = string.Empty;
                if (m.IsPublic) return true;
                if (includeInternal && (m.IsAssembly || m.IsFamilyOrAssembly))
                {
                    accessPrefix = m.IsFamilyOrAssembly ? "protected internal " : "internal ";
                    return true;
                }
                if (includeHooks && (m.IsVirtual || m.IsAbstract))
                {
                    if (m.IsFamily) { accessPrefix = "protected "; return true; }
                    if (m.IsFamilyOrAssembly) { accessPrefix = "protected internal "; return true; }
                    if (m.IsAssembly) { accessPrefix = "internal "; return true; }
                }
                return false;
            }

            foreach (var field in type.GetFields(flags))
            {
                if (field.IsSpecialName || field.Name == "value__") continue;
                if (field.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;
                if (IsGeneratedWeaveName(field.Name)) continue;

                bool visible = field.IsPublic || (allowInternal && (field.IsAssembly || field.IsFamilyOrAssembly));
                if (!visible || IsSkippedHeroInternal(field.Name, field.IsPublic)) continue;

                if (field.IsStatic)
                {
                    if (field.IsLiteral && !field.IsInitOnly)
                    {
                        var sig = $"const {FormatType(field.FieldType)} {field.Name} = {FormatDefault(field.GetRawConstantValue(), field.FieldType)}";
                        items.Add((true, -1, field.Name, 0, sig));
                    }
                    else if (field.IsInitOnly)
                    {
                        var sig = $"static readonly {FormatType(field.FieldType)} {field.Name}";
                        items.Add((true, -1, field.Name, 0, sig));
                    }
                }
                else if (type.IsValueType && field.IsPublic)
                {
                    var ro = field.IsInitOnly ? "readonly " : string.Empty;
                    items.Add((false, -1, field.Name, 0, $"{ro}{FormatType(field.FieldType)} {field.Name}"));
                }
            }

            foreach (var prop in type.GetProperties(flags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;
                var getter = prop.GetMethod;
                if (getter == null || !MethodVisible(getter, allowInternal, allowHooks, out var accessPrefix)) continue;
                if (IsSkippedHeroInternal(prop.Name, getter.IsPublic)) continue;
                if (getter.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;
                if (IsInheritedNoise(getter)) continue;

                var setter = prop.SetMethod;
                var setterVisible = setter != null && MethodVisible(setter, allowInternal, allowHooks, out _);
                var accessor = setterVisible ? "{ get; set; }" : "{ get; }";
                var modPrefix = getter.IsStatic ? "static " : (allowHooks && getter.IsAbstract ? "abstract " : (allowHooks && getter.IsVirtual && !getter.IsFinal ? "virtual " : string.Empty));
                var sig = $"{accessPrefix}{modPrefix}{FormatType(prop.PropertyType)} {prop.Name} {accessor}";
                items.Add((getter.IsStatic, 0, prop.Name, 0, sig));
            }

            foreach (var method in type.GetMethods(flags))
            {
                if (method.IsSpecialName) continue;
                if (!MethodVisible(method, allowInternal, allowHooks, out var accessPrefix)) continue;
                if (IsSkippedHeroInternal(method.Name, method.IsPublic)) continue;
                if (method.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;
                if (IsGeneratedWeaveName(method.Name)) continue;
                if (IsInheritedNoise(method)) continue;

                var modPrefix = method.IsStatic ? "static " : (allowHooks && method.IsAbstract ? "abstract " : (allowHooks && method.IsVirtual && !method.IsFinal ? "virtual " : string.Empty));
                var genericArgs = method.IsGenericMethodDefinition
                    ? "<" + string.Join(", ", method.GetGenericArguments().Select(a => a.Name)) + ">"
                    : string.Empty;
                var parms = method.GetParameters();
                var paramText = string.Join(", ", parms.Select(FormatParameter));
                var sig = $"{accessPrefix}{modPrefix}{FormatType(method.ReturnType)} {method.Name}{genericArgs}({paramText})";
                items.Add((method.IsStatic, 1, method.Name, parms.Length, sig));
            }

            return items
                .OrderByDescending(i => i.IsStatic)
                .ThenBy(i => i.KindOrder)
                .ThenBy(i => i.Name, StringComparer.Ordinal)
                .ThenBy(i => i.ParamCount)
                .ThenBy(i => i.Text, StringComparer.Ordinal)
                .Select(i => i.Text)
                .ToList();
        }

        static bool IsGeneratedWeaveName(string name)
        {
            return name.StartsWith("<", StringComparison.Ordinal) ||
                   name.StartsWith("RpcLogic___", StringComparison.Ordinal) ||
                   name.StartsWith("RpcWriter___", StringComparison.Ordinal) ||
                   name.StartsWith("RpcReader___", StringComparison.Ordinal) ||
                   name.StartsWith("NetworkInitialize", StringComparison.Ordinal) ||
                   name.StartsWith("UserLogic_", StringComparison.Ordinal);
        }

        static bool IsInheritedNoise(MethodInfo method)
        {
            var baseDecl = method.GetBaseDefinition().DeclaringType;
            if (baseDecl == null) return false;
            if (baseDecl == typeof(object) || baseDecl == typeof(ValueType) || baseDecl == typeof(Enum))
                return true;
            var ns = baseDecl.Namespace;
            if (string.IsNullOrEmpty(ns)) return false;
            return ns.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                   ns.StartsWith("FishNet", StringComparison.Ordinal);
        }

        static string FormatParameter(ParameterInfo p)
        {
            var sb = new StringBuilder();
            var pt = p.ParameterType;
            if (pt.IsByRef)
            {
                pt = pt.GetElementType();
                if (p.IsOut) sb.Append("out ");
                else if (p.IsIn) sb.Append("in ");
                else sb.Append("ref ");
            }
            else if (p.IsDefined(typeof(ParamArrayAttribute), false))
            {
                sb.Append("params ");
            }

            sb.Append(FormatType(pt)).Append(' ').Append(p.Name);
            if (p.HasDefaultValue)
                sb.Append(" = ").Append(FormatDefault(p.DefaultValue, pt));
            return sb.ToString();
        }

        static string FormatDefault(object value, Type pt)
        {
            if (value == null) return pt.IsValueType && Nullable.GetUnderlyingType(pt) == null ? "default" : "null";
            if (value is bool b) return b ? "true" : "false";
            if (value is string s) return $"\"{s}\"";
            if (value is char c) return $"'{c}'";
            if (value is float f) return f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "f";
            if (value is double d) return d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            if (pt.IsEnum)
            {
                var enumName = Enum.GetName(pt, value);
                return enumName != null ? $"{pt.Name}.{enumName}" : $"({pt.Name}){value}";
            }
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        static string FormatType(Type t)
        {
            if (t == null) return "void";
            if (t.IsByRef) return FormatType(t.GetElementType());
            if (Aliases.TryGetValue(t, out var alias)) return alias;

            if (t.IsArray)
            {
                var rank = t.GetArrayRank();
                var commas = rank > 1 ? new string(',', rank - 1) : string.Empty;
                return $"{FormatType(t.GetElementType())}[{commas}]";
            }

            var nullable = Nullable.GetUnderlyingType(t);
            if (nullable != null) return FormatType(nullable) + "?";

            if (t.IsGenericParameter) return t.Name;

            var name = t.Name;
            var tick = name.IndexOf('`');
            if (tick >= 0) name = name.Substring(0, tick);

            if (t.IsNested && !t.IsGenericParameter)
                name = FormatNestedPrefix(t.DeclaringType) + "." + name;

            if (!t.IsGenericType) return name;

            var args = t.GetGenericArguments();
            return $"{name}<{string.Join(", ", args.Select(FormatType))}>";
        }

        static string FormatNestedPrefix(Type declaring)
        {
            var name = declaring.Name;
            var tick = name.IndexOf('`');
            if (tick >= 0) name = name.Substring(0, tick);
            return declaring.IsNested ? FormatNestedPrefix(declaring.DeclaringType) + "." + name : name;
        }
    }
}
