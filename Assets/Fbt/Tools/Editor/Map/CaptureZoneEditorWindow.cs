using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Interactive Editor tool for positioning and validating dynamic 5x3 capture zones
    /// (and single-zone override) in <see cref="MapMetadata"/> via both a 2D tactical minimap
    /// and terrain-draped 3D Scene View drag handles.
    /// </summary>
    public sealed partial class CaptureZoneEditorWindow : EditorWindow
    {
        static readonly string[] GridSnapLabels = { "Нет", "16 u", "32 u", "64 u" };
        static readonly float[] GridSnapValues = { 0f, 16f, 32f, 64f };

        [SerializeField] MapMetadata metadata;
        [SerializeField] TextAsset navAsset;
        [SerializeField] int selectedSlot = 7; // C2 Mid
        [SerializeField] int columnFilter = -1; // -1 = all columns
        [SerializeField] bool showSceneOverlay = true;
        [SerializeField] bool showPaths = true;
        [SerializeField] bool showSpawns = true;
        [SerializeField] bool showGridLines = true;
        [SerializeField] bool showNavOverlay;
        [SerializeField] bool showCoverageOnNav = true;
        [SerializeField] bool autoSnapNav = true;
        [SerializeField] int gridSnapIndex = 2; // 32 u
        [SerializeField] bool showAdvancedFoldout;

        Vector2 scrollPos;
        Texture2D minimapTex;
        bool triedLoadMinimap;

        int draggingMapSlot = int.MinValue;
        int dragUndoGroup = -1;
        bool hasHoverSim;
        Vector2 hoverSimPos;

        GUIStyle headerStyle;
        GUIStyle cellButtonStyle;
        GUIStyle mapTagStyle;
        GUIStyle badgeOkStyle;
        GUIStyle badgeErrStyle;
        GUIStyle subLabelStyle;

        [MenuItem("Fbt/Map/Capture Zone Editor")]
        public static void OpenFromMenu() => Open();

        public static void Open(MapMetadata targetMetadata = null, TextAsset targetNav = null)
        {
            var win = GetWindow<CaptureZoneEditorWindow>("Capture Zones");
            win.minSize = new Vector2(560f, 640f);
            if (targetMetadata != null) win.metadata = targetMetadata;
            if (targetNav != null) win.navAsset = targetNav;
            win.AutoBindTargetsIfMissing();
            win.MarkMetricsDirty();
            win.Show();
            win.Focus();
            SceneView.RepaintAll();
        }

        void OnEnable()
        {
            wantsMouseMove = true;
            AutoBindTargetsIfMissing();
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += OnUndoRedo;
            MarkMetricsDirty();
            SceneView.RepaintAll();
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= OnUndoRedo;
            DestroyNavOverlay();
            DestroySceneTextures();
            SceneView.RepaintAll();
        }

        void OnUndoRedo()
        {
            MarkMetricsDirty();
            Repaint();
            SceneView.RepaintAll();
        }

        void AutoBindTargetsIfMissing()
        {
            var sceneMap = FindFirstObjectByType<MapWorld>();
            if (metadata == null)
            {
                if (sceneMap != null && sceneMap.Metadata != null)
                    metadata = sceneMap.Metadata;
                else
                    metadata = AssetDatabase.LoadAssetAtPath<MapMetadata>(DefaultMetadataPath);
            }

            if (navAsset == null)
            {
                if (sceneMap != null && sceneMap.NavAsset != null)
                    navAsset = sceneMap.NavAsset;
                else
                    navAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultNavPath);
            }

            selectedSlot = Mathf.Clamp(selectedSlot, 0, RoundState.ZoneSlotCount - 1);
        }

        MapWorld FindMatchingMapWorld()
        {
            var map = FindFirstObjectByType<MapWorld>();
            if (map != null && (metadata == null || map.Metadata == metadata))
                return map;
            return null;
        }

        bool HasValidSlotArray() =>
            metadata != null
            && metadata.CaptureZonePositions != null
            && metadata.CaptureZonePositions.Length == RoundState.ZoneSlotCount;

        bool IsSlotVisibleByFilter(int index) =>
            columnFilter < 0 || SlotColumn(index) == columnFilter;

        float GridSnapUnits() =>
            gridSnapIndex >= 0 && gridSnapIndex < GridSnapValues.Length ? GridSnapValues[gridSnapIndex] : 0f;

        void SelectSlot(int index)
        {
            if (index < 0 || index >= RoundState.ZoneSlotCount) return;
            if (selectedSlot == index && selectedPath0.Count > 0) return;
            selectedSlot = index;
            if (columnFilter >= 0 && SlotColumn(index) != columnFilter)
            {
                columnFilter = -1;
                navOverlayDirty = true;
            }
            RefreshSelectedPathsOnly();
            Repaint();
            SceneView.RepaintAll();
        }

        void SetSlotPosition(int index, Vector2 simPos, string undoLabel)
        {
            if (!HasValidSlotArray() || index < 0 || index >= RoundState.ZoneSlotCount) return;
            if ((metadata.CaptureZonePositions[index] - simPos).sqrMagnitude < 1e-4f) return;

            Undo.RecordObject(metadata, undoLabel);
            metadata.CaptureZonePositions[index] = simPos;
            EditorUtility.SetDirty(metadata);

            InvalidateSceneRings();
            if (draggingMapSlot != int.MinValue || sceneDragging)
            {
                // Fast single-slot update during continuous drag; full coverage updates on release.
                slotMetrics[index] = EvaluateZone(
                    simPos,
                    SlotColumn(index),
                    index == selectedSlot ? selectedPath0 : null,
                    index == selectedSlot ? selectedPath1 : null,
                    exactSim: false);
                RecountValidSlots();
                navOverlayDirty = true;
            }
            else
            {
                MarkMetricsDirty();
            }

            Repaint();
            SceneView.RepaintAll();
        }

        void SetOverridePosition(Vector2 simPos, string undoLabel)
        {
            if (metadata == null) return;
            if ((metadata.CaptureZoneCenter - simPos).sqrMagnitude < 1e-4f) return;

            Undo.RecordObject(metadata, undoLabel);
            metadata.CaptureZoneCenter = simPos;
            EditorUtility.SetDirty(metadata);
            MarkMetricsDirty();
            Repaint();
            SceneView.RepaintAll();
        }

        void EnsureWindowStyles()
        {
            if (headerStyle != null) return;

            headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
            };

            cellButtonStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                fontSize = 11,
                padding = new RectOffset(4, 4, 4, 4),
            };

            mapTagStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                normal = { textColor = Color.white },
            };

            badgeOkStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { textColor = OkColor },
            };

            badgeErrStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                normal = { textColor = ErrorColor },
            };

            subLabelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(0.72f, 0.76f, 0.82f, 1f) },
            };
        }

        void EnsureMinimapTexture()
        {
            if (triedLoadMinimap) return;
            triedLoadMinimap = true;
            minimapTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArenaMinimapPath);
        }

        void OnGUI()
        {
            EnsureWindowStyles();
            EnsureMinimapTexture();
            HandleWindowHotkeys();

            if (Event.current.type == EventType.Layout)
                EnsureMetricsUpToDate();

            DrawTargetToolbar();
            if (metadata == null)
            {
                EditorGUILayout.HelpBox("Назначьте MapMetadata (например, Assets/Art/Maps/Fuyuki/FuyukiMetadata.asset).", MessageType.Info);
                return;
            }

            if (!string.IsNullOrEmpty(navLoadError))
                EditorGUILayout.HelpBox($"Nav: {navLoadError}", MessageType.Warning);

            DrawDisplayToolbar();

            if (!metadata.OverrideCaptureZone && !HasValidSlotArray())
            {
                EditorGUILayout.HelpBox(
                    $"В MapMetadata.CaptureZonePositions сейчас {(metadata.CaptureZonePositions != null ? metadata.CaptureZonePositions.Length : 0)} элементов (нужно {RoundState.ZoneSlotCount}).",
                    MessageType.Warning);
                if (GUILayout.Button("Инициализировать 15 зон (5×3) по Nav", GUILayout.Height(28f)))
                {
                    Undo.RecordObject(metadata, "Initialize Capture Zone Grid");
                    metadata.CaptureZonePositions = BuildAutoGridPositions();
                    EditorUtility.SetDirty(metadata);
                    MarkMetricsDirty();
                    SceneView.RepaintAll();
                }
                return;
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(scrollPos))
            {
                scrollPos = scroll.scrollPosition;

                if (!metadata.OverrideCaptureZone)
                    DrawColumnFilterBar();

                DrawTacticalMap();
                DrawSummaryStrip();

                if (!metadata.OverrideCaptureZone)
                    DrawMatrixSelector();

                DrawSelectedZonePanel();
                DrawAdvancedSection();
            }
        }

        void HandleWindowHotkeys()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown || metadata == null || EditorGUIUtility.editingTextField) return;
            if (e.keyCode == KeyCode.F)
            {
                if (metadata.OverrideCaptureZone)
                    FrameSimPointInScene(metadata.CaptureZoneCenter);
                else if (HasValidSlotArray())
                    FrameSimPointInScene(metadata.CaptureZonePositions[selectedSlot]);
                e.Use();
            }
        }

        void DrawTargetToolbar()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    metadata = (MapMetadata)EditorGUILayout.ObjectField("Metadata", metadata, typeof(MapMetadata), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        MarkMetricsDirty();
                        SceneView.RepaintAll();
                    }

                    bool isDirty = metadata != null && EditorUtility.IsDirty(metadata);
                    var prevBg = GUI.backgroundColor;
                    if (isDirty) GUI.backgroundColor = new Color(0.45f, 0.88f, 0.52f, 1f);
                    using (new EditorGUI.DisabledScope(metadata == null))
                    {
                        if (GUILayout.Button(isDirty ? "Сохранить *" : "Сохранить", GUILayout.Width(92f)))
                        {
                            EditorUtility.SetDirty(metadata);
                            AssetDatabase.SaveAssets();
                        }
                    }
                    GUI.backgroundColor = prevBg;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    navAsset = (TextAsset)EditorGUILayout.ObjectField("Nav (.bytes)", navAsset, typeof(TextAsset), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        EnsureNavLoaded(force: true);
                        MarkMetricsDirty();
                        SceneView.RepaintAll();
                    }

                    if (GUILayout.Button("Обновить Nav", GUILayout.Width(92f)))
                    {
                        EnsureNavLoaded(force: true);
                        MarkMetricsDirty();
                        SceneView.RepaintAll();
                    }
                }
            }
        }

        void DrawDisplayToolbar()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    showSceneOverlay = GUILayout.Toggle(showSceneOverlay, "Scene 3D", EditorStyles.miniButtonLeft);
                    showPaths = GUILayout.Toggle(showPaths, "Пути A*", EditorStyles.miniButtonMid);
                    showSpawns = GUILayout.Toggle(showSpawns, "Спавны", EditorStyles.miniButtonMid);
                    showGridLines = GUILayout.Toggle(showGridLines, "Сетка 5×3", EditorStyles.miniButtonMid);
                    showNavOverlay = GUILayout.Toggle(showNavOverlay, "Нав-карта", EditorStyles.miniButtonRight);
                    if (EditorGUI.EndChangeCheck())
                    {
                        if (showNavOverlay) navOverlayDirty = true;
                        SceneView.RepaintAll();
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    autoSnapNav = GUILayout.Toggle(autoSnapNav, "Авто-снап к Nav", GUILayout.Width(130f));

                    GUILayout.Label("Шаг:", GUILayout.Width(32f));
                    gridSnapIndex = EditorGUILayout.Popup(gridSnapIndex, GridSnapLabels, GUILayout.Width(64f));

                    if (showNavOverlay)
                    {
                        EditorGUI.BeginChangeCheck();
                        showCoverageOnNav = GUILayout.Toggle(showCoverageOnNav, "Подсветка покрытия", GUILayout.Width(145f));
                        if (EditorGUI.EndChangeCheck()) navOverlayDirty = true;
                    }

                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(!nav.IsLoaded || !hasSpawns))
                    {
                        if (GUILayout.Button("Точная проверка (Sim)", GUILayout.Width(148f)))
                            RunExactSimulationValidation();
                    }
                }
            }
        }

        void DrawColumnFilterBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawFilterTab(-1, "Все (15)", new Color(0.82f, 0.85f, 0.90f, 1f));
                for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                    DrawFilterTab(c, ColumnShortLabels[c], ColumnColors[c]);
            }
        }

        void DrawFilterTab(int col, string label, Color tint)
        {
            bool active = columnFilter == col;
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = active ? Color.Lerp(tint, Color.white, 0.25f) : Color.Lerp(tint, Color.gray, 0.55f);
            if (GUILayout.Button(label, active ? EditorStyles.miniButtonMid : EditorStyles.miniButton, GUILayout.Height(21f)))
            {
                if (columnFilter != col)
                {
                    columnFilter = col;
                    if (col >= 0 && SlotColumn(selectedSlot) != col)
                        SelectSlot(RoundState.ZoneSlotIndex(col, SlotRow(selectedSlot)));
                    navOverlayDirty = true;
                    SceneView.RepaintAll();
                }
            }
            GUI.backgroundColor = prevBg;
        }

        void DrawSummaryStrip()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                if (metadata.OverrideCaptureZone)
                {
                    GUILayout.Label(
                        overrideMetrics.AllOk ? "Override-зона: OK" : $"Override-зона: {overrideMetrics.IssueText}",
                        overrideMetrics.AllOk ? badgeOkStyle : badgeErrStyle);
                }
                else
                {
                    bool allOk = validSlotCount == RoundState.ZoneSlotCount;
                    GUILayout.Label(
                        allOk ? $"Валидация: {validSlotCount}/{RoundState.ZoneSlotCount} OK" : $"Проблемы: {RoundState.ZoneSlotCount - validSlotCount} из {RoundState.ZoneSlotCount}",
                        allOk ? badgeOkStyle : badgeErrStyle);

                    if (!allOk && GUILayout.Button("К ошибке", GUILayout.Width(76f)))
                        SelectNextInvalidSlot();

                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"Покрытие арены: {arenaCoveragePercent:0.0}%", EditorStyles.miniBoldLabel);
                }
            }
        }

        void SelectNextInvalidSlot()
        {
            for (int step = 1; step <= RoundState.ZoneSlotCount; step++)
            {
                int idx = (selectedSlot + step) % RoundState.ZoneSlotCount;
                if (slotMetrics[idx].Computed && !slotMetrics[idx].AllOk)
                {
                    SelectSlot(idx);
                    FrameSimPointInScene(metadata.CaptureZonePositions[idx]);
                    return;
                }
            }
        }

        void DrawMatrixSelector()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Сетка 5×3 (клик — выбрать, повторный — навести камеру в Scene)", EditorStyles.miniBoldLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(38f);
                    for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                    {
                        var prev = GUI.contentColor;
                        GUI.contentColor = ColumnColors[c];
                        GUILayout.Label(ColumnShortLabels[c], EditorStyles.centeredGreyMiniLabel, GUILayout.ExpandWidth(true));
                        GUI.contentColor = prev;
                    }
                }

                // Draw Top (row 2) down to Bot (row 0) to match map orientation.
                for (int r = RoundState.ZoneRowCount - 1; r >= 0; r--)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(RowShortLabels[r], EditorStyles.miniBoldLabel, GUILayout.Width(34f), GUILayout.Height(34f));
                        for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                        {
                            int idx = RoundState.ZoneSlotIndex(c, r);
                            var m = slotMetrics[idx];
                            bool isSelected = idx == selectedSlot;
                            bool invalid = m.Computed && !m.AllOk;
                            bool dimmed = columnFilter >= 0 && columnFilter != c;

                            Color tint = invalid ? ErrorColor : ColumnColors[c];
                            var prevBg = GUI.backgroundColor;
                            if (isSelected)
                                GUI.backgroundColor = Color.Lerp(tint, Color.white, 0.35f);
                            else if (dimmed)
                                GUI.backgroundColor = Color.Lerp(tint, Color.black, 0.55f);
                            else
                                GUI.backgroundColor = Color.Lerp(tint, Color.gray, 0.40f);

                            string status = invalid ? "<color=#ff6060>!</color>" : "<color=#7dff9c>✓</color>";
                            string timing = m.Computed && m.HasNav && hasSpawns && float.IsFinite(m.WalkTime0) && float.IsFinite(m.WalkTime1)
                                ? $"{m.WalkTime0:0.0}/{m.WalkTime1:0.0}с"
                                : "—";
                            string caption = $"<b>{SlotCode(idx)}</b> {status}\n<size=9>{timing}</size>";

                            if (GUILayout.Button(caption, cellButtonStyle, GUILayout.Height(34f), GUILayout.ExpandWidth(true)))
                            {
                                if (isSelected)
                                    FrameSimPointInScene(metadata.CaptureZonePositions[idx]);
                                else
                                    SelectSlot(idx);
                            }
                            GUI.backgroundColor = prevBg;
                        }
                    }
                }
            }
        }

        void DrawSelectedZonePanel()
        {
            bool isOverride = metadata.OverrideCaptureZone;
            int slot = isOverride ? -1 : selectedSlot;
            int col = isOverride ? -1 : SlotColumn(slot);
            int row = isOverride ? -1 : SlotRow(slot);
            Vector2 pos = isOverride ? metadata.CaptureZoneCenter : metadata.CaptureZonePositions[slot];
            ZoneMetrics m = isOverride ? overrideMetrics : slotMetrics[slot];

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string title = isOverride
                    ? "Одиночная зона (OverrideCaptureZone)"
                    : $"Зона #{slot} — {SlotTitle(slot)}  ·  {RowDescriptions[row]}";
                GUILayout.Label(title, headerStyle);
                if (!isOverride)
                    GUILayout.Label(ColumnDescriptions[col], subLabelStyle);

                EditorGUILayout.Space(4f);

                // Source coordinate inputs.
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    float prevLabelW = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 42f;
                    float nx = EditorGUILayout.FloatField("Sim X", pos.x);
                    float ny = EditorGUILayout.FloatField("Sim Y", pos.y);
                    EditorGUIUtility.labelWidth = prevLabelW;
                    if (EditorGUI.EndChangeCheck())
                    {
                        var edited = new Vector2(Mathf.Round(nx), Mathf.Round(ny));
                        if (isOverride) SetOverridePosition(edited, "Edit Override Capture Zone");
                        else SetSlotPosition(slot, edited, "Edit Capture Zone");
                    }
                }

                float groundZ = nav.IsLoaded ? nav.GroundHeight(pos.x, pos.y) : 0f;
                float u = WorldScale.MetersPerUnit;
                GUILayout.Label(
                    $"Unity: ({pos.x * u:0.00}, {groundZ * u:0.00}, {pos.y * u:0.00}) м   ·   Высота: {groundZ:0} u   ·   Радиус: {RoundState.DefaultZoneRadius:0} u ({RoundState.DefaultZoneRadius * u:0.0} м)",
                    subLabelStyle);

                EditorGUILayout.Space(4f);

                // Quick actions.
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Камера Scene (F)"))
                        FrameSimPointInScene(pos);

                    using (new EditorGUI.DisabledScope(!nav.IsLoaded))
                    {
                        if (GUILayout.Button("Привязать к Nav"))
                        {
                            Vector2 snapped = ApplySnapping(pos, forceNavSnap: true);
                            if (isOverride) SetOverridePosition(snapped, "Snap Override Capture Zone");
                            else SetSlotPosition(slot, snapped, "Snap Capture Zone");
                        }
                    }

                    if (!isOverride && col != 2 && hasSpawns)
                    {
                        int oppCol = RoundState.ZoneColumnCount - 1 - col;
                        int oppIdx = RoundState.ZoneSlotIndex(oppCol, row);
                        if (GUILayout.Button($"Зеркало → C{oppCol}·{RowShortLabels[row]}"))
                        {
                            float midX = (spawn0Sim.X + spawn1Sim.X) * 0.5f;
                            var mirrored = ApplySnapping(new Vector2(2f * midX - pos.x, pos.y));
                            SetSlotPosition(oppIdx, mirrored, "Mirror Capture Zone");
                            SelectSlot(oppIdx);
                        }
                    }
                }

                EditorGUILayout.Space(6f);

                // Validation metrics breakdown.
                DrawMetricsDetails(m, col);
            }
        }

        void DrawMetricsDetails(ZoneMetrics m, int col)
        {
            if (!m.Computed) return;

            if (!m.AllOk && !string.IsNullOrEmpty(m.IssueText))
                EditorGUILayout.HelpBox(m.IssueText, MessageType.Error);

            DrawMetricLine(
                "Проходимость (ZoneArena)",
                !m.HasNav ? "нет nav" : (m.WalkableInArena && m.InMainComponent ? "OK" : (!m.WalkableInArena ? "Непроходимо!" : "Изолированный участок!")),
                !m.HasNav || (m.WalkableInArena && m.InMainComponent));

            if (hasSpawns)
            {
                bool spawnsOk = m.OutsideSpawn0 && m.OutsideSpawn1;
                DrawMetricLine(
                    "Дистанция до спавнов (> 1200 u)",
                    $"Синие {m.DistSpawn0:0} u  |  Красные {m.DistSpawn1:0} u",
                    spawnsOk);
            }

            if (m.HasNav && hasSpawns)
            {
                string modeTag = m.ExactVerified ? "Sim 60 Гц" : "A*";
                string t0Str = float.IsFinite(m.WalkTime0) ? $"{m.WalkTime0:0.0} с" : "∞";
                string t1Str = float.IsFinite(m.WalkTime1) ? $"{m.WalkTime1:0.0} с" : "∞";
                DrawMetricLine(
                    $"Ход {SlowestHeroSpeed:0} u/s ({modeTag})",
                    $"Синие {t0Str}  |  Красные {t1Str}",
                    float.IsFinite(m.WalkTime0) && float.IsFinite(m.WalkTime1));

                string marginStr = float.IsFinite(m.CaptureMargin)
                    ? $"{m.CaptureMargin:+0.0;-0.0} с  (мин. +{MinCaptureMarginSeconds:0.0} с)"
                    : "недостижимо";
                DrawMetricLine("Запас до конца захвата", marginStr, m.MarginOk);

                if (col == 2)
                {
                    string symStr = float.IsFinite(m.SymmetryDelta)
                        ? $"{m.SymmetryDelta:0.0} с  (макс. {MaxCenterSymmetryDeltaSeconds:0.0} с)"
                        : "—";
                    DrawMetricLine("Симметрия центра |t0 - t1|", symStr, m.SymmetryOk);
                }
            }
        }

        void DrawMetricLine(string label, string value, bool ok)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, GUILayout.Width(200f));
                var prev = GUI.contentColor;
                GUI.contentColor = ok ? OkColor : ErrorColor;
                GUILayout.Label(value, EditorStyles.miniBoldLabel);
                GUI.contentColor = prev;
            }
        }

        void DrawAdvancedSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                showAdvancedFoldout = EditorGUILayout.Foldout(showAdvancedFoldout, "Дополнительно (Override-зона / сброс сетки)", true);
                if (!showAdvancedFoldout) return;

                EditorGUI.BeginChangeCheck();
                bool ovr = EditorGUILayout.ToggleLeft(
                    "OverrideCaptureZone (одна фиксированная зона вместо сетки 5×3)",
                    metadata.OverrideCaptureZone);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(metadata, "Toggle Override Capture Zone");
                    metadata.OverrideCaptureZone = ovr;
                    EditorUtility.SetDirty(metadata);
                    MarkMetricsDirty();
                    SceneView.RepaintAll();
                }

                EditorGUILayout.Space(4f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Привязать все 15 зон к Nav"))
                        SnapAllSlotsToNav();

                    if (GUILayout.Button("Сбросить 15 зон по авто-сетке"))
                    {
                        if (EditorUtility.DisplayDialog(
                            "Сброс сетки зон",
                            "Заменить все 15 позиций CaptureZonePositions равномерной сеткой по границам ZoneArena?\n(Можно отменить через Ctrl+Z)",
                            "Сбросить",
                            "Отмена"))
                        {
                            Undo.RecordObject(metadata, "Reset Capture Zone Grid");
                            metadata.CaptureZonePositions = BuildAutoGridPositions();
                            EditorUtility.SetDirty(metadata);
                            MarkMetricsDirty();
                            SceneView.RepaintAll();
                        }
                    }
                }

                EditorGUILayout.HelpBox(
                    "Изменения сохраняются в MapMetadata (FuyukiMetadata.asset) и сразу подхватываются при следующем запуске Play Mode. Перезапекание nav нужно только если вы хотите обновить зону исключения уличных пропов вокруг новых центров.",
                    MessageType.None);
            }
        }

        void SnapAllSlotsToNav()
        {
            if (!HasValidSlotArray() || !nav.IsLoaded) return;
            Undo.RecordObject(metadata, "Snap All Capture Zones to Nav");
            for (int i = 0; i < RoundState.ZoneSlotCount; i++)
                metadata.CaptureZonePositions[i] = ApplySnapping(metadata.CaptureZonePositions[i], forceNavSnap: true);
            EditorUtility.SetDirty(metadata);
            MarkMetricsDirty();
            SceneView.RepaintAll();
        }
    }
}
