using System;
using System.Globalization;
using System.IO;
using System.Text;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Lightweight F11 toggleable overlay for <see cref="PerfSpikeTracker"/>: records >20 ms frame spikes
    /// silently at zero steady-state allocation, renders live averages and recent spikes at 4 Hz when open,
    /// and exports a paste-ready report on Shift+F11 or button click (clipboard + persistentDataPath/perf_spikes.txt).
    /// </summary>
    sealed class PerfSpikeOverlay
    {
        const float RefreshInterval = 0.25f;
        const int MaxShownSpikes = 8;
        static readonly double StampTicksToMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        readonly VisualElement container;
        readonly Label liveLabel;
        readonly Label avgLabel;
        readonly Label summaryLabel;
        readonly Label[] spikeLabels = new Label[MaxShownSpikes];
        readonly Label toastLabel;
        readonly FrameTiming[] frameTimings = new FrameTiming[1];
        readonly StringBuilder sb = new StringBuilder(256);

        bool visible;
        float refreshAccum;
        float toastRemaining;
        int warmupFrames = 6;
        long lastEndFrameStamp;
        bool wasFocused = true;
        Simulation lastTrackedWorld;

        public bool IsVisible => visible;

        public PerfSpikeOverlay(VisualElement hudRoot)
        {
            container = new VisualElement
            {
                name = "perf-spike-overlay",
                pickingMode = PickingMode.Ignore,
            };
            container.style.position = Position.Absolute;
            container.style.top = 42f;
            container.style.right = 12f;
            container.style.width = 560f;
            container.style.paddingLeft = 10f;
            container.style.paddingRight = 10f;
            container.style.paddingTop = 8f;
            container.style.paddingBottom = 8f;
            container.style.backgroundColor = new Color(0.04f, 0.055f, 0.085f, 0.90f);
            container.style.borderTopWidth = 1f;
            container.style.borderBottomWidth = 1f;
            container.style.borderLeftWidth = 1f;
            container.style.borderRightWidth = 1f;
            var border = new Color(0.32f, 0.45f, 0.62f, 0.55f);
            container.style.borderTopColor = border;
            container.style.borderBottomColor = border;
            container.style.borderLeftColor = border;
            container.style.borderRightColor = border;
            container.style.borderTopLeftRadius = 4f;
            container.style.borderTopRightRadius = 4f;
            container.style.borderBottomLeftRadius = 4f;
            container.style.borderBottomRightRadius = 4f;
            container.style.display = DisplayStyle.None;

            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 4f;

            var title = MakeText("СПАЙКИ КАДРА (>20 мс)  ·  F11 скрыть · Shift+F11 копировать", 11f, new Color(0.95f, 0.82f, 0.46f, 1f), bold: true);
            header.Add(title);

            var btnRow = new VisualElement { pickingMode = PickingMode.Ignore };
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.Add(MakeButton("Копировать", ExportReport));
            btnRow.Add(MakeButton("Сброс", ResetStats));
            header.Add(btnRow);
            container.Add(header);

            liveLabel = MakeText("", 11f, new Color(0.86f, 0.93f, 1f, 1f));
            liveLabel.style.marginBottom = 2f;
            container.Add(liveLabel);

            avgLabel = MakeText("", 10.5f, new Color(0.72f, 0.80f, 0.90f, 1f));
            avgLabel.style.marginBottom = 4f;
            container.Add(avgLabel);

            summaryLabel = MakeText("", 11f, new Color(1f, 0.68f, 0.45f, 1f), bold: true);
            summaryLabel.style.marginBottom = 4f;
            container.Add(summaryLabel);

            for (int i = 0; i < MaxShownSpikes; i++)
            {
                var lbl = MakeText("", 10f, new Color(0.88f, 0.88f, 0.92f, 0.95f));
                lbl.style.display = DisplayStyle.None;
                lbl.style.marginBottom = 1f;
                spikeLabels[i] = lbl;
                container.Add(lbl);
            }

            toastLabel = MakeText("", 10.5f, new Color(0.48f, 0.95f, 0.62f, 1f));
            toastLabel.style.display = DisplayStyle.None;
            toastLabel.style.marginTop = 4f;
            container.Add(toastLabel);

            hudRoot?.Add(container);
        }

        static Label MakeText(string text, float size, Color color, bool bold = false)
        {
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.style.fontSize = size;
            lbl.style.color = color;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.marginLeft = 0f;
            lbl.style.marginRight = 0f;
            lbl.style.marginTop = 0f;
            lbl.style.marginBottom = 0f;
            lbl.style.paddingLeft = 0f;
            lbl.style.paddingRight = 0f;
            lbl.style.paddingTop = 0f;
            lbl.style.paddingBottom = 0f;
            if (bold) lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            return lbl;
        }

        static Button MakeButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.fontSize = 10f;
            btn.style.height = 18f;
            btn.style.paddingLeft = 6f;
            btn.style.paddingRight = 6f;
            btn.style.paddingTop = 0f;
            btn.style.paddingBottom = 0f;
            btn.style.marginLeft = 4f;
            btn.style.backgroundColor = new Color(0.16f, 0.22f, 0.32f, 0.95f);
            btn.style.color = new Color(0.92f, 0.96f, 1f, 1f);
            btn.style.borderTopWidth = 1f;
            btn.style.borderBottomWidth = 1f;
            btn.style.borderLeftWidth = 1f;
            btn.style.borderRightWidth = 1f;
            var bc = new Color(0.4f, 0.55f, 0.72f, 0.65f);
            btn.style.borderTopColor = bc;
            btn.style.borderBottomColor = bc;
            btn.style.borderLeftColor = bc;
            btn.style.borderRightColor = bc;
            btn.style.borderTopLeftRadius = 3f;
            btn.style.borderTopRightRadius = 3f;
            btn.style.borderBottomLeftRadius = 3f;
            btn.style.borderBottomRightRadius = 3f;
            return btn;
        }

        public void HandleInput(Keyboard kb, bool editingText)
        {
            if (kb == null || editingText) return;
            if (kb.f11Key.wasPressedThisFrame)
            {
                bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (shift)
                {
                    ExportReport();
                }
                else
                {
                    visible = !visible;
                    container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                    if (visible)
                    {
                        refreshAccum = RefreshInterval;
                        RefreshView();
                    }
                }
            }
        }

        public void EndFrame(GameNet net, Simulation world, bool inLobby)
        {
            if (!ReferenceEquals(world, lastTrackedWorld))
            {
                lastTrackedWorld = world;
                warmupFrames = 6;
                lastEndFrameStamp = 0;
            }

            bool focused = Application.isFocused;
            if (!focused)
            {
                wasFocused = false;
                lastEndFrameStamp = 0;
            }
            else if (!wasFocused)
            {
                wasFocused = true;
                warmupFrames = Math.Max(warmupFrames, 2);
                lastEndFrameStamp = 0;
            }

            float dt = Time.unscaledDeltaTime;
            long nowStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            float frameMs;
            if (lastEndFrameStamp == 0)
            {
                frameMs = dt * 1000f;
            }
            else
            {
                long elapsed = nowStamp - lastEndFrameStamp;
                frameMs = elapsed > 0 ? (float)(elapsed * StampTicksToMs) : 0f;
            }
            lastEndFrameStamp = nowStamp;
            if (frameMs > 2000f)
                warmupFrames = Math.Max(warmupFrames, 2);

            float gpuMs = 0f;
            if (visible)
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, frameTimings) > 0)
                    gpuMs = (float)frameTimings[0].gpuFrameTime;
            }

            int unitCount = world != null ? world.Units.Count : 0;
            bool isHost = net != null && (net.IsHostAuthority || net.IsSoloSandbox);
            PerfSpikeTracker.SetFrameCounters(unitCount, isHost);

            bool ignoreSpike = warmupFrames > 0 || inLobby || (world != null && world.IsSimulationPaused) || !Application.isFocused;
            if (warmupFrames > 0) warmupFrames--;
            PerfSpikeTracker.EndFrame(frameMs, gpuMs, Time.realtimeSinceStartup, ignoreSpike);

            if (toastRemaining > 0f)
            {
                toastRemaining -= dt;
                if (toastRemaining <= 0f)
                {
                    toastRemaining = 0f;
                    toastLabel.style.display = DisplayStyle.None;
                }
            }

            if (!visible) return;
            refreshAccum += dt;
            if (refreshAccum >= RefreshInterval)
            {
                refreshAccum = 0f;
                RefreshView();
            }
        }

        void ResetStats()
        {
            PerfSpikeTracker.Reset();
            ShowToast("Счётчик спайков сброшен");
            RefreshView();
        }

        void ExportReport()
        {
            string report = PerfSpikeTracker.BuildReport();
            GUIUtility.systemCopyBuffer = report;
            string savedNote = "";
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "perf_spikes.txt");
                File.WriteAllText(path, report, Encoding.UTF8);
                savedNote = " + perf_spikes.txt";
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"PerfSpikeOverlay: failed writing perf_spikes.txt: {ex.Message}");
            }
            ShowToast("Отчёт скопирован в буфер" + savedNote);
            if (!visible)
            {
                visible = true;
                container.style.display = DisplayStyle.Flex;
            }
            RefreshView();
        }

        void ShowToast(string msg)
        {
            toastLabel.text = msg;
            toastLabel.style.display = DisplayStyle.Flex;
            toastRemaining = 3f;
        }

        void RefreshView()
        {
            var inv = CultureInfo.InvariantCulture;
            float avgFrame = PerfSpikeTracker.AvgFrameMs;
            int estFps = avgFrame > 0.1f ? Mathf.RoundToInt(1000f / avgFrame) : 0;

            sb.Clear();
            sb.Append(PerfSpikeTracker.LastIsHost ? "HOST" : "CLIENT")
              .Append(" · FPS ~").Append(estFps)
              .Append(" · Frame ").Append(avgFrame.ToString("0.0", inv)).Append("ms");
            if (PerfSpikeTracker.AvgGpuMs > 0.05f)
                sb.Append(" · GPU ").Append(PerfSpikeTracker.AvgGpuMs.ToString("0.0", inv)).Append("ms");
            sb.Append(" · Юниты ").Append(PerfSpikeTracker.LastUnitCount)
              .Append(" · VFX ").Append(PerfSpikeTracker.LastVfxEffects)
              .Append(" (").Append(PerfSpikeTracker.LastVfxDraws).Append("dc / ")
              .Append(PerfSpikeTracker.LastVfxParticles).Append("p / ")
              .Append(PerfSpikeTracker.LastVfxLights).Append("lt");
            if (PerfSpikeTracker.LastVfxRefract) sb.Append(" / REFRACT");
            sb.Append(')');
            if (PerfSpikeTracker.LastSnapCompBytes > 0)
            {
                sb.Append(" · Snap ").Append(PerfSpikeTracker.LastSnapCompBytes)
                  .Append("B/").Append(PerfSpikeTracker.LastSnapChunks).Append('c');
                if (PerfSpikeTracker.LastNetStarving)
                    sb.Append(" STARVE");
            }
            else if (PerfSpikeTracker.LastNetStarving)
            {
                sb.Append(" · Net STARVE");
            }
            liveLabel.text = sb.ToString();

            sb.Clear();
            sb.Append("Средние мс: ")
              .Append("Sim ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.Sim).ToString("0.0", inv))
              .Append(" · NetW ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.NetWrite).ToString("0.0", inv))
              .Append(" · NetR ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.NetRead).ToString("0.0", inv))
              .Append(" · Units ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.Units).ToString("0.0", inv))
              .Append(" · FoW ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.FoW).ToString("0.0", inv))
              .Append(" · VfxS ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.VfxStep).ToString("0.0", inv))
              .Append(" · VfxD ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.VfxDraw).ToString("0.0", inv))
              .Append(" · Hud ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.Hud).ToString("0.0", inv))
              .Append(" · Map ").Append(PerfSpikeTracker.GetAvgScopeMs(PerfScope.Map).ToString("0.0", inv))
              .Append(" · Other ").Append(PerfSpikeTracker.AvgOtherMs.ToString("0.0", inv));
            avgLabel.text = sb.ToString();

            sb.Clear();
            sb.Append("Пиков >20мс: ").Append(PerfSpikeTracker.TotalSpikes);
            if (PerfSpikeTracker.TotalFreezes > 0)
            {
                sb.Append(" · Фризов >=500мс: ").Append(PerfSpikeTracker.TotalFreezes);
                if (PerfSpikeTracker.HasWorstFreeze)
                {
                    var wf = PerfSpikeTracker.WorstFreeze;
                    sb.Append(" (макс ").Append(wf.FrameMs.ToString("0", inv)).Append("ms ")
                      .Append(PerfSpikeTracker.BlameName(wf.TopBlame)).Append(')');
                }
            }
            if (PerfSpikeTracker.HasWorst)
            {
                var w = PerfSpikeTracker.WorstSpike;
                sb.Append(" · Макс: ").Append(w.FrameMs.ToString("0.0", inv)).Append("ms (")
                  .Append(PerfSpikeTracker.BlameName(w.TopBlame)).Append(')');
            }
            summaryLabel.text = sb.ToString();

            int shown = Math.Min(MaxShownSpikes, PerfSpikeTracker.RecordedCount);
            for (int i = 0; i < MaxShownSpikes; i++)
            {
                if (i < shown)
                {
                    var s = PerfSpikeTracker.GetRecentSpike(i);
                    spikeLabels[i].text = PerfSpikeTracker.FormatSpikeLine(in s);
                    spikeLabels[i].style.display = DisplayStyle.Flex;
                }
                else
                {
                    spikeLabels[i].style.display = DisplayStyle.None;
                }
            }
        }
    }
}
