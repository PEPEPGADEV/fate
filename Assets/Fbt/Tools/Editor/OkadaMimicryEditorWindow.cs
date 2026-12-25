using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Visual editor window for configuring Okada Izo's Shimatsuken (R) skill mimicry mapping across all playable heroes.
    /// Reads real hero portraits and ability icons from <c>Fbt.View</c> resources and writes explicit overrides directly into
    /// <c>okada_abilities.kv.txt</c> (<see cref="OkadaShimatsuken.MimicryKvName"/>) with instant live reload (no C# recompile).
    /// </summary>
    public sealed class OkadaMimicryEditorWindow : EditorWindow
    {
        const string OkadaKvAssetPath = "Assets/Data/Resources/npc/heroes/okada/okada_abilities.kv.txt";
        static readonly string[] SlotKeys = { "Q", "W", "E", "D", "F", "R", "T", "G" };
        static readonly HashSet<string> SkippedTechnicalTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "IkkiBookDash",
            "ZenitsuRouteOrder",
            "NanayaFRouteOrder",
        };

        enum FilterMode
        {
            All = 0,
            Mismatches = 1,
            KvOverrides = 2,
        }

        sealed class AbilityRow
        {
            public string HeroLoadout;
            public string HeroName;
            public string SlotLabel;
            public string Title;
            public string TypeName;
            public Texture2D Icon;
            public bool IsPure;
            public bool IsCombo;
            public string CodeDefaultKind; // "Auto" or explicit form name
            public string AutoParryForm;
            public string AutoObserveForm;
            public bool AutoHasMismatch => CodeDefaultKind == "Auto" && AutoParryForm != AutoObserveForm;
            public OkadaShimatsukenForm SavedKvOverride;   // None = use code default / Auto
            public OkadaShimatsukenForm CurrentKvOverride; // None = use code default / Auto

            public bool IsDirty => SavedKvOverride != CurrentKvOverride;

            public string EffectiveParryForm =>
                CurrentKvOverride != OkadaShimatsukenForm.None ? CurrentKvOverride.ToString() : AutoParryForm;

            public string EffectiveObserveForm =>
                CurrentKvOverride != OkadaShimatsukenForm.None ? CurrentKvOverride.ToString() : AutoObserveForm;

            public bool HasEffectiveMismatch =>
                CurrentKvOverride == OkadaShimatsukenForm.None && AutoHasMismatch;
        }

        sealed class HeroGroup
        {
            public string Loadout;
            public string Name;
            public Texture2D Portrait;
            public readonly List<AbilityRow> Rows = new List<AbilityRow>();
        }

        static readonly (OkadaShimatsukenForm Form, string ShortLabel, string RuDesc, Color Color)[] FormDefs =
        {
            (OkadaShimatsukenForm.DashSlash,     "Dash",    "Рывок-прорез",                  new Color(0.24f, 0.62f, 0.94f)),
            (OkadaShimatsukenForm.WindBlade,     "Wind",    "Снаряд-волна",                  new Color(0.18f, 0.76f, 0.72f)),
            (OkadaShimatsukenForm.ShadowAmbush,  "Ambush",  "Кувырок за спину",              new Color(0.66f, 0.42f, 0.95f)),
            (OkadaShimatsukenForm.CrossCleaver,  "Cleaver", "X-разрез + рез хила",           new Color(0.92f, 0.54f, 0.22f)),
            (OkadaShimatsukenForm.FlurryCounter, "Flurry",  "2-ударная Pure серия + Dispel", new Color(0.88f, 0.26f, 0.30f)),
            (OkadaShimatsukenForm.DelayedCut,    "Delayed", "Метка + подрыв на R",           new Color(0.86f, 0.72f, 0.22f)),
        };

        readonly List<HeroGroup> heroes = new List<HeroGroup>();
        readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        int selectedHeroIndex = -1; // -1 = All heroes
        string searchQuery = "";
        FilterMode filterMode = FilterMode.All;
        Vector2 heroListScroll;
        Vector2 rowListScroll;
        string statusBanner;
        double statusBannerUntil;

        GUIStyle headerStyle;
        GUIStyle boldLabelStyle;
        GUIStyle mutedLabelStyle;
        GUIStyle badgeStyle;
        GUIStyle cardStyle;

        [MenuItem("Fbt/Okada/Shimatsuken Mimicry Editor")]
        public static void Open()
        {
            var win = GetWindow<OkadaMimicryEditorWindow>("Okada Mimicry");
            win.minSize = new Vector2(980f, 620f);
            win.Show();
            win.Focus();
        }

        void OnEnable()
        {
            ReloadAll();
        }

        void EnsureStyles()
        {
            if (headerStyle != null) return;
            headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 };
            boldLabelStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
            mutedLabelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(0.68f, 0.70f, 0.74f) },
                richText = true,
            };
            badgeStyle = new GUIStyle(EditorStyles.miniButton)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(4, 4, 1, 1),
            };
            cardStyle = new GUIStyle("HelpBox")
            {
                padding = new RectOffset(8, 8, 6, 6),
                margin = new RectOffset(2, 4, 3, 3),
            };
        }

        void ReloadAll()
        {
            heroes.Clear();
            LoadAllKvFilesIntoHeroData();

            var mkProp = typeof(Ability).GetProperty("MimicKind", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var estProj = typeof(Ability).GetMethod("EstimateProjectileHitDamage", BindingFlags.Instance | BindingFlags.NonPublic);
            var estDash = typeof(Ability).GetMethod("EstimateDashHitDamage", BindingFlags.Instance | BindingFlags.NonPublic);

            var sim = new Simulation();
            foreach (var loadout in Loadouts.PlayableHeroes)
            {
                var unit = sim.Spawn(0, System.Numerics.Vector2.Zero, 2000f, 330f, loadout);
                var hv = HeroVisual.For(loadout);
                string heroName = !string.IsNullOrEmpty(hv?.Name) ? hv.Name : loadout;

                var group = new HeroGroup
                {
                    Loadout = loadout,
                    Name = heroName,
                    Portrait = hv?.PortraitTexture ?? LoadHudTexture(hv?.Portrait),
                };

                var slots = Loadouts.Slots(loadout);
                var seenIndices = new HashSet<int>();
                var seenTypes = new HashSet<string>(StringComparer.Ordinal);

                void TryAddAbility(int abIdx, string slotLabel)
                {
                    if (abIdx < 0 || abIdx >= unit.Abilities.Count) return;
                    var ab = unit.Abilities[abIdx];
                    if (ab == null || ab.IsPassiveFor(unit)) return;
                    string typeName = ab.GetType().Name;
                    if (SkippedTechnicalTypes.Contains(typeName)) return;
                    if (!seenTypes.Add(typeName)) return;

                    var vis = AbilityVisual.For(ab, unit);
                    string title = !string.IsNullOrEmpty(vis?.Title) ? vis.Title : typeName;
                    var icon = vis?.IconTexture ?? LoadHudTexture(vis?.Icon);

                    string mk = mkProp?.GetValue(ab)?.ToString() ?? "Auto";
                    var dk = ab.DamageKindFor(unit);
                    bool ut = ab.RequiresUnitTargetFor(unit);
                    bool hasProj = estProj != null && ab.GetType().GetMethod("EstimateProjectileHitDamage", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType != typeof(Ability);
                    bool hasDash = estDash != null && ab.GetType().GetMethod("EstimateDashHitDamage", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType != typeof(Ability);

                    string obsForm = mk != "Auto" ? mk
                        : dk == DamageKind.None ? nameof(OkadaShimatsukenForm.DelayedCut)
                        : ut ? nameof(OkadaShimatsukenForm.ShadowAmbush)
                        : nameof(OkadaShimatsukenForm.CrossCleaver);

                    string parryForm = mk != "Auto" ? mk
                        : hasProj ? nameof(OkadaShimatsukenForm.WindBlade)
                        : dk == DamageKind.None ? nameof(OkadaShimatsukenForm.DelayedCut)
                        : ut ? nameof(OkadaShimatsukenForm.ShadowAmbush)
                        : hasDash ? nameof(OkadaShimatsukenForm.DashSlash)
                        : nameof(OkadaShimatsukenForm.CrossCleaver);

                    OkadaShimatsuken.TryGetMimicryOverride(typeName, out var kvForm);

                    group.Rows.Add(new AbilityRow
                    {
                        HeroLoadout = loadout,
                        HeroName = heroName,
                        SlotLabel = slotLabel,
                        Title = title,
                        TypeName = typeName,
                        Icon = icon,
                        IsPure = dk == DamageKind.Pure,
                        IsCombo = ab.IsComboFor(unit),
                        CodeDefaultKind = mk,
                        AutoParryForm = parryForm,
                        AutoObserveForm = obsForm,
                        SavedKvOverride = kvForm,
                        CurrentKvOverride = kvForm,
                    });
                }

                for (int s = 0; s < slots.Count && s < SlotKeys.Length; s++)
                {
                    int idx = slots[s];
                    if (idx < 0) continue;
                    seenIndices.Add(idx);
                    TryAddAbility(idx, SlotKeys[s]);
                }

                for (int idx = 0; idx < unit.Abilities.Count; idx++)
                {
                    if (seenIndices.Contains(idx)) continue;
                    TryAddAbility(idx, "ДОП");
                }

                heroes.Add(group);
            }
        }

        static void LoadAllKvFilesIntoHeroData()
        {
            if (!Directory.Exists("Assets/Data/Resources/npc")) return;
            var files = Directory.GetFiles("Assets/Data/Resources/npc", "*.kv.txt", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var path in files)
                HeroData.Load(File.ReadAllText(path));
        }

        Texture2D LoadHudTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (iconCache.TryGetValue(resourcePath, out var tex)) return tex;
            tex = Resources.Load<Texture2D>(resourcePath);
            iconCache[resourcePath] = tex;
            return tex;
        }

        int CountDirty()
        {
            int n = 0;
            for (int i = 0; i < heroes.Count; i++)
                for (int j = 0; j < heroes[i].Rows.Count; j++)
                    if (heroes[i].Rows[j].IsDirty) n++;
            return n;
        }

        int CountTotalOverrides()
        {
            int n = 0;
            for (int i = 0; i < heroes.Count; i++)
                for (int j = 0; j < heroes[i].Rows.Count; j++)
                    if (heroes[i].Rows[j].CurrentKvOverride != OkadaShimatsukenForm.None) n++;
            return n;
        }

        void OnGUI()
        {
            EnsureStyles();
            DrawTopToolbar();
            DrawLegendBar();

            EditorGUILayout.BeginHorizontal();
            DrawHeroSidebar();
            DrawAbilityList();
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(statusBanner) && EditorApplication.timeSinceStartup < statusBannerUntil)
                EditorGUILayout.HelpBox(statusBanner, MessageType.Info);
        }

        void DrawTopToolbar()
        {
            int dirty = CountDirty();
            int overrides = CountTotalOverrides();

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Okada Shimatsuken (R) — Редактор форм", EditorStyles.boldLabel);
            GUILayout.Space(8f);
            GUILayout.Label($"KV-правок: {overrides}", EditorStyles.miniLabel);
            if (dirty > 0)
            {
                var prevCol = GUI.contentColor;
                GUI.contentColor = new Color(1f, 0.82f, 0.30f);
                GUILayout.Label($"  •  Не сохранено: {dirty}", EditorStyles.boldLabel);
                GUI.contentColor = prevCol;
            }
            GUILayout.FlexibleSpace();

            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = dirty > 0 ? new Color(0.32f, 0.82f, 0.42f) : new Color(0.55f, 0.65f, 0.58f);
            if (GUILayout.Button(dirty > 0 ? $"Save to KV ({dirty})" : "Save to KV", EditorStyles.toolbarButton, GUILayout.Width(115f)))
                SaveToKv();
            GUI.backgroundColor = prevBg;

            using (new EditorGUI.DisabledScope(dirty == 0))
            {
                if (GUILayout.Button("Revert", EditorStyles.toolbarButton, GUILayout.Width(62f)))
                    RevertUnsaved();
            }

            if (GUILayout.Button("Copy Overrides", EditorStyles.toolbarButton, GUILayout.Width(104f)))
                CopyOverridesToClipboard();

            if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(58f)))
                ReloadAll();

            EditorGUILayout.EndHorizontal();

            // Search & filter bar
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Поиск:", GUILayout.Width(44f));
            searchQuery = GUILayout.TextField(searchQuery, EditorStyles.toolbarSearchField, GUILayout.Width(240f));
            if (!string.IsNullOrEmpty(searchQuery) && GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(22f)))
                searchQuery = "";

            GUILayout.Space(12f);
            filterMode = (FilterMode)GUILayout.Toolbar((int)filterMode, new[]
            {
                "Все скиллы",
                "Расхождения парир/подсм ⚠",
                "Только KV-правки",
            }, EditorStyles.toolbarButton, GUILayout.Width(540f));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        void DrawLegendBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label("Формы R:", EditorStyles.miniBoldLabel, GUILayout.Width(58f));
            for (int i = 0; i < FormDefs.Length; i++)
            {
                var def = FormDefs[i];
                var prevBg = GUI.backgroundColor;
                GUI.backgroundColor = def.Color;
                GUILayout.Box(def.ShortLabel, badgeStyle, GUILayout.Width(56f), GUILayout.Height(18f));
                GUI.backgroundColor = prevBg;
                GUILayout.Label(def.RuDesc, EditorStyles.miniLabel);
                GUILayout.Space(6f);
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        void DrawHeroSidebar()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(226f));
            heroListScroll = EditorGUILayout.BeginScrollView(heroListScroll, false, true);

            DrawHeroSidebarItem(-1, "ВСЕ ГЕРОИ", null, CountTotalOverrides(), CountAllMismatches(), CountDirty());

            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                int kvCount = 0, misCount = 0, dirtyCount = 0;
                for (int j = 0; j < h.Rows.Count; j++)
                {
                    if (h.Rows[j].CurrentKvOverride != OkadaShimatsukenForm.None) kvCount++;
                    if (h.Rows[j].HasEffectiveMismatch) misCount++;
                    if (h.Rows[j].IsDirty) dirtyCount++;
                }
                DrawHeroSidebarItem(i, h.Name, h.Portrait, kvCount, misCount, dirtyCount);
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        int CountAllMismatches()
        {
            int n = 0;
            for (int i = 0; i < heroes.Count; i++)
                for (int j = 0; j < heroes[i].Rows.Count; j++)
                    if (heroes[i].Rows[j].HasEffectiveMismatch) n++;
            return n;
        }

        void DrawHeroSidebarItem(int index, string label, Texture2D portrait, int kvCount, int misCount, int dirtyCount)
        {
            bool selected = selectedHeroIndex == index;
            var prevBg = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = new Color(0.32f, 0.56f, 0.90f);

            var rect = EditorGUILayout.BeginHorizontal(EditorStyles.helpBox, GUILayout.Height(38f));
            GUI.backgroundColor = prevBg;

            if (portrait != null)
            {
                var pRect = GUILayoutUtility.GetRect(32f, 32f, GUILayout.Width(32f), GUILayout.Height(32f));
                GUI.DrawTexture(pRect, portrait, ScaleMode.ScaleToFit);
            }
            else
                GUILayout.Space(6f);

            EditorGUILayout.BeginVertical();
            GUILayout.Space(2f);
            GUILayout.Label(dirtyCount > 0 ? $"{label} *" : label, selected ? EditorStyles.boldLabel : EditorStyles.label);
            string sub = kvCount > 0 ? $"KV: {kvCount}" : "дефолт";
            if (misCount > 0) sub += $"  •  ⚠ {misCount}";
            GUILayout.Label(sub, mutedLabelStyle);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                selectedHeroIndex = index;
                rowListScroll = Vector2.zero;
                Repaint();
                Event.current.Use();
            }
        }

        void DrawAbilityList()
        {
            EditorGUILayout.BeginVertical();
            rowListScroll = EditorGUILayout.BeginScrollView(rowListScroll);

            int shown = 0;
            for (int i = 0; i < heroes.Count; i++)
            {
                if (selectedHeroIndex >= 0 && selectedHeroIndex != i) continue;
                var h = heroes[i];

                var matching = new List<AbilityRow>();
                for (int j = 0; j < h.Rows.Count; j++)
                    if (MatchesFilter(h.Rows[j])) matching.Add(h.Rows[j]);
                if (matching.Count == 0) continue;

                EditorGUILayout.BeginHorizontal();
                if (h.Portrait != null)
                {
                    var hpRect = GUILayoutUtility.GetRect(28f, 28f, GUILayout.Width(28f), GUILayout.Height(28f));
                    GUI.DrawTexture(hpRect, h.Portrait, ScaleMode.ScaleToFit);
                    GUILayout.Space(4f);
                }
                GUILayout.Label($"{h.Name}  ({h.Loadout})", headerStyle);
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                for (int j = 0; j < matching.Count; j++)
                {
                    DrawAbilityRow(matching[j]);
                    shown++;
                }
                GUILayout.Space(8f);
            }

            if (shown == 0)
                EditorGUILayout.HelpBox("Нет способностей под текущий фильтр.", MessageType.Info);

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        bool MatchesFilter(AbilityRow row)
        {
            if (filterMode == FilterMode.Mismatches && !row.HasEffectiveMismatch) return false;
            if (filterMode == FilterMode.KvOverrides && row.CurrentKvOverride == OkadaShimatsukenForm.None) return false;
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string q = searchQuery.Trim();
                bool hit = row.HeroName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || row.HeroLoadout.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || row.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || row.TypeName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || row.EffectiveParryForm.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!hit) return false;
            }
            return true;
        }

        void DrawAbilityRow(AbilityRow row)
        {
            var prevBg = GUI.backgroundColor;
            if (row.IsDirty) GUI.backgroundColor = new Color(1f, 0.94f, 0.72f);
            EditorGUILayout.BeginHorizontal(cardStyle, GUILayout.Height(48f));
            GUI.backgroundColor = prevBg;

            // Ability icon
            if (row.Icon != null)
            {
                var iconRect = GUILayoutUtility.GetRect(40f, 40f, GUILayout.Width(40f), GUILayout.Height(40f));
                GUI.DrawTexture(iconRect, row.Icon, ScaleMode.ScaleToFit);
            }
            else
                GUILayout.Box(row.SlotLabel, GUILayout.Width(40f), GUILayout.Height(40f));

            GUILayout.Space(6f);

            // Title + slot + status line
            EditorGUILayout.BeginVertical(GUILayout.MinWidth(330f));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Box(row.SlotLabel, badgeStyle, GUILayout.Width(34f), GUILayout.Height(17f));
            GUILayout.Label(row.IsDirty ? $"{row.Title} *" : row.Title, boldLabelStyle);
            if (row.IsPure)
            {
                var pBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.88f, 0.44f, 0.95f);
                GUILayout.Box("PURE", badgeStyle, GUILayout.Width(38f), GUILayout.Height(16f));
                GUI.backgroundColor = pBg;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            string hint;
            if (row.CurrentKvOverride != OkadaShimatsukenForm.None)
                hint = $"{row.TypeName}  •  <color=#7EE081>KV → {row.CurrentKvOverride}</color>";
            else if (row.AutoHasMismatch)
                hint = $"{row.TypeName}  •  <color=#FFD166>⚠ авто: парир {row.AutoParryForm} / подсм {row.AutoObserveForm}</color>";
            else
                hint = $"{row.TypeName}  •  дефолт → {row.AutoParryForm}";
            GUILayout.Label(hint, mutedLabelStyle);
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();

            // 7 form buttons: Auto + 6 Shimatsuken forms
            EditorGUILayout.BeginVertical();
            GUILayout.Space(9f);
            EditorGUILayout.BeginHorizontal();

            bool isAuto = row.CurrentKvOverride == OkadaShimatsukenForm.None;
            DrawFormToggle(isAuto, "Auto", new Color(0.50f, 0.54f, 0.60f), 46f, () => row.CurrentKvOverride = OkadaShimatsukenForm.None);

            for (int i = 0; i < FormDefs.Length; i++)
            {
                var def = FormDefs[i];
                bool isSelectedKv = row.CurrentKvOverride == def.Form;
                bool isAutoResult = isAuto && row.AutoParryForm == def.Form.ToString();
                Color col = isSelectedKv ? def.Color : (isAutoResult ? Color.Lerp(def.Color, Color.gray, 0.55f) : new Color(0.28f, 0.29f, 0.32f));
                DrawFormToggle(isSelectedKv || isAutoResult, def.ShortLabel, col, 60f, () =>
                {
                    row.CurrentKvOverride = def.Form;
                }, isOutlineOnly: !isSelectedKv && isAutoResult);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        static void DrawFormToggle(bool active, string label, Color color, float width, Action onClick, bool isOutlineOnly = false)
        {
            var prevBg = GUI.backgroundColor;
            var prevContent = GUI.contentColor;
            GUI.backgroundColor = active ? color : new Color(0.32f, 0.33f, 0.36f);
            GUI.contentColor = active && !isOutlineOnly ? Color.white : (isOutlineOnly ? new Color(0.95f, 0.95f, 0.95f) : new Color(0.75f, 0.77f, 0.80f));
            var style = active && !isOutlineOnly ? EditorStyles.miniButtonMid : EditorStyles.miniButton;
            if (GUILayout.Button(label, style, GUILayout.Width(width), GUILayout.Height(24f)))
                onClick();
            GUI.backgroundColor = prevBg;
            GUI.contentColor = prevContent;
        }

        void RevertUnsaved()
        {
            for (int i = 0; i < heroes.Count; i++)
                for (int j = 0; j < heroes[i].Rows.Count; j++)
                    heroes[i].Rows[j].CurrentKvOverride = heroes[i].Rows[j].SavedKvOverride;
            ShowBanner("Несохранённые изменения отменены.");
        }

        void CopyOverridesToClipboard()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                bool headerWritten = false;
                for (int j = 0; j < h.Rows.Count; j++)
                {
                    var r = h.Rows[j];
                    if (r.CurrentKvOverride == OkadaShimatsukenForm.None) continue;
                    if (!headerWritten) { sb.AppendLine($"=== {h.Name} ({h.Loadout}) ==="); headerWritten = true; }
                    sb.AppendLine($"{r.SlotLabel,-3} {r.TypeName,-22} -> {r.CurrentKvOverride}");
                }
            }
            if (sb.Length == 0) sb.AppendLine("(нет KV-переопределений)");
            EditorGUIUtility.systemCopyBuffer = sb.ToString();
            ShowBanner("Список KV-правок скопирован в буфер обмена.");
        }

        void SaveToKv()
        {
            if (!File.Exists(OkadaKvAssetPath))
            {
                EditorUtility.DisplayDialog("Ошибка", $"Файл не найден: {OkadaKvAssetPath}", "OK");
                return;
            }

            var blockSb = new StringBuilder();
            blockSb.AppendLine($"\t\"{OkadaShimatsuken.MimicryKvName}\"");
            blockSb.AppendLine("\t{");
            blockSb.AppendLine("\t\t\"BaseClass\"\t\t\t\t\t\t\"ability_lua\"");
            blockSb.AppendLine("\t\t\"AbilityValues\"");
            blockSb.AppendLine("\t\t{");

            int savedCount = 0;
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                bool heroComment = false;
                for (int j = 0; j < h.Rows.Count; j++)
                {
                    var r = h.Rows[j];
                    if (r.CurrentKvOverride == OkadaShimatsukenForm.None) continue;
                    if (!heroComment)
                    {
                        blockSb.AppendLine($"\t\t\t// {h.Loadout}");
                        heroComment = true;
                    }
                    blockSb.AppendLine($"\t\t\t\"{r.TypeName}\"\t\t\"{r.CurrentKvOverride}\"");
                    savedCount++;
                }
            }

            blockSb.AppendLine("\t\t}");
            blockSb.Append("\t}");

            string text = File.ReadAllText(OkadaKvAssetPath, Encoding.UTF8);
            var rx = new Regex(@"\t""okada_shimatsuken_mimicry""\s*\{[\s\S]*?\t\t\}\s*\r?\n\t\}", RegexOptions.Multiline);
            string updated;
            if (rx.IsMatch(text))
            {
                updated = rx.Replace(text, blockSb.ToString(), 1);
            }
            else
            {
                int lastBrace = text.LastIndexOf('}');
                if (lastBrace < 0)
                {
                    EditorUtility.DisplayDialog("Ошибка", "Не удалось найти закрывающую скобку DOTAAbilities.", "OK");
                    return;
                }
                updated = text.Substring(0, lastBrace).TrimEnd() + "\r\n\r\n" + blockSb.ToString() + "\r\n}\r\n";
            }

            File.WriteAllText(OkadaKvAssetPath, updated, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            HeroData.Load(updated);
            AssetDatabase.ImportAsset(OkadaKvAssetPath);

            for (int i = 0; i < heroes.Count; i++)
                for (int j = 0; j < heroes[i].Rows.Count; j++)
                    heroes[i].Rows[j].SavedKvOverride = heroes[i].Rows[j].CurrentKvOverride;

            ShowBanner($"Сохранено {savedCount} KV-правок в {OkadaKvAssetPath} (действует сразу, без перекомпиляции).");
        }

        void ShowBanner(string msg)
        {
            statusBanner = msg;
            statusBannerUntil = EditorApplication.timeSinceStartup + 6.0;
            Repaint();
        }
    }
}
