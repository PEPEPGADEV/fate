using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.View
{
    /// <summary>
    /// Renders one or two world-anchored Tsukihime field-QTE reticles (shrinking approach ring,
    /// obsidian keycap core, individual parry/fail judge badges, and expanding screen-space shockwaves)
    /// for <see cref="LocalIllusionOverlay"/>.
    /// </summary>
    internal sealed class LocalIllusionFieldQteView
    {
        const float QteCanvasSize = 240f;
        const float CoreRadius = 34f;
        const float TargetRadius = 48f;
        const float ApproachStartRadius = 108f;
        const float ApproachMinRadius = 37f;
        const float MinDualHorizontalSepPct = 24f;

        static readonly Color ObsidianCore = new Color(0.028f, 0.022f, 0.052f, 0.88f);
        static readonly Color DarkOutline = new Color(0.02f, 0.015f, 0.035f, 0.98f);
        static readonly Color CrimsonAccent = LocalIllusionTsukihimeRenderer.CrimsonAccent;
        static readonly Color CrimsonSoft = LocalIllusionTsukihimeRenderer.CrimsonSoft;
        static readonly Color RingApproachIce = new Color(0.91f, 0.97f, 1.00f, 0.96f);
        static readonly Color RingPerfectGold = new Color(1.00f, 0.89f, 0.36f, 1f);
        static readonly Color RingPerfectFlare = LocalIllusionTsukihimeRenderer.RingPerfectFlare;
        static readonly Color RingLateCrimson = new Color(1.00f, 0.16f, 0.28f, 0.98f);
        static readonly Color WinCyan = new Color(0.40f, 0.93f, 1.00f, 1f);

        sealed class ReticleSlot
        {
            public readonly VisualElement Anchor;
            public readonly VisualElement RingCanvas;
            public readonly Label KeyLabel;
            public readonly Label CaptionLabel;
            public readonly Label JudgeLabel;
            readonly HudMeshBuilder ringMesh = new HudMeshBuilder(1024, 3072);

            public bool RingVisible;
            public bool ShockwaveIsWin;
            public float Progress;
            public float SweetSpot = 0.72f;
            public float JudgeFlashRemaining;
            public float ShockwaveRemaining;
            public Vector2 ScreenPct = new Vector2(50f, 30f);
            public string ShownKeyText;

            public ReticleSlot(VisualElement parent, string suffix)
            {
                Anchor = new VisualElement { name = $"illusion-qte-anchor{suffix}", pickingMode = PickingMode.Ignore };
                Anchor.style.position = Position.Absolute;
                Anchor.style.width = QteCanvasSize;
                Anchor.style.height = QteCanvasSize;
                Anchor.style.marginLeft = -QteCanvasSize * 0.5f;
                Anchor.style.marginTop = -QteCanvasSize * 0.5f;
                Anchor.style.alignItems = Align.Center;
                Anchor.style.justifyContent = Justify.Center;
                Anchor.style.display = DisplayStyle.None;
                parent.Add(Anchor);

                RingCanvas = new VisualElement { name = $"illusion-qte-ring{suffix}", pickingMode = PickingMode.Ignore };
                RingCanvas.StretchToParentSize();
                RingCanvas.generateVisualContent += DrawRing;
                Anchor.Add(RingCanvas);

                KeyLabel = CreateQteLabel(26, 0f, Color.white, 1.4f);
                KeyLabel.style.left = QteCanvasSize * 0.5f - CoreRadius;
                KeyLabel.style.top = QteCanvasSize * 0.5f - CoreRadius;
                KeyLabel.style.width = CoreRadius * 2f;
                KeyLabel.style.height = CoreRadius * 2f;
                KeyLabel.usageHints |= UsageHints.DynamicTransform | UsageHints.DynamicColor;
                Anchor.Add(KeyLabel);

                CaptionLabel = CreateQteLabel(11, 2.4f, CrimsonSoft, 1.2f);
                CaptionLabel.style.top = 44;
                Anchor.Add(CaptionLabel);

                JudgeLabel = CreateQteLabel(18, 2.2f, Color.white, 1.4f);
                JudgeLabel.style.top = 186;
                JudgeLabel.style.display = DisplayStyle.None;
                Anchor.Add(JudgeLabel);
            }

            public void TriggerJudge(string text, bool win, float flashDuration = 0.68f)
            {
                JudgeFlashRemaining = flashDuration;
                ShockwaveRemaining = 0.42f;
                ShockwaveIsWin = win;
                JudgeLabel.text = text;
                JudgeLabel.style.color = win ? WinCyan : CrimsonAccent;
                JudgeLabel.style.display = DisplayStyle.Flex;
            }

            public void TickTimers(float dt)
            {
                if (JudgeFlashRemaining > 0f)
                    JudgeFlashRemaining = Mathf.Max(0f, JudgeFlashRemaining - dt);
                if (ShockwaveRemaining > 0f)
                    ShockwaveRemaining = Mathf.Max(0f, ShockwaveRemaining - dt);
            }

            public void Hide()
            {
                RingVisible = false;
                JudgeFlashRemaining = 0f;
                ShockwaveRemaining = 0f;
                ShownKeyText = null;
                Anchor.style.display = DisplayStyle.None;
                JudgeLabel.style.display = DisplayStyle.None;
            }

            public void Dispose()
            {
                RingCanvas.generateVisualContent -= DrawRing;
            }

            void DrawRing(MeshGenerationContext mgc)
            {
                if (!RingVisible) return;
                var r = RingCanvas.contentRect;
                if (r.width < 10f || r.height < 10f) return;

                var mb = ringMesh;
                mb.Clear();

                var c = new Vector2(r.width * 0.5f, r.height * 0.5f);
                float p = Mathf.Clamp01(Progress);
                float sweet = Mathf.Clamp(SweetSpot, 0.2f, 0.92f);
                bool inSweet = Mathf.Abs(p - sweet) <= 0.14f;
                bool late = p > sweet + 0.16f;

                mb.AddRing(c, TargetRadius, 12f, WithAlpha(inSweet ? RingPerfectGold : CrimsonAccent, inSweet ? 0.24f : 0.12f), segments: 56);
                mb.AddDisc(c, CoreRadius, ObsidianCore, segments: 48);
                mb.AddRing(c, CoreRadius, 2.2f, WithAlpha(inSweet ? RingPerfectGold : (late ? RingLateCrimson : CrimsonAccent), 0.94f), segments: 48);
                mb.AddRing(c, CoreRadius - 3.2f, 0.9f, new Color(1f, 1f, 1f, 0.18f), segments: 44);

                float remDeg = Mathf.Clamp01(1f - p) * 360f;
                if (remDeg > 2f)
                    mb.AddArc(c, CoreRadius + 5.8f, 1.8f, -90f, remDeg, new Color(1f, 0.96f, 0.97f, 0.72f));

                Color targetCol = inSweet ? RingPerfectFlare : Color.Lerp(CrimsonSoft, Color.white, 0.52f);
                mb.AddRing(c, TargetRadius, inSweet ? 10.5f : 6.5f, WithAlpha(inSweet ? RingPerfectGold : CrimsonAccent, inSweet ? 0.36f : 0.20f), segments: 56);
                mb.AddRing(c, TargetRadius, inSweet ? 3.2f : 2.3f, WithAlpha(targetCol, inSweet ? 1.0f : 0.92f), segments: 56);
                EmitDiagonalTicks(mb, c, TargetRadius - 5f, TargetRadius + (inSweet ? 9.5f : 6.5f), 1.9f, WithAlpha(inSweet ? RingPerfectFlare : CrimsonSoft, 0.90f));

                float approachR = Mathf.Max(ApproachMinRadius, TargetRadius + (sweet - p) * ((ApproachStartRadius - TargetRadius) / sweet));
                Color approachCol = late ? RingLateCrimson : (inSweet ? RingPerfectGold : RingApproachIce);
                mb.AddRing(c, approachR, 8.5f, WithAlpha(approachCol, inSweet ? 0.34f : 0.18f), segments: 64);
                mb.AddRing(c, approachR, 5.0f, WithAlpha(DarkOutline, 0.44f), segments: 64);
                mb.AddRing(c, approachR, 3.0f, WithAlpha(approachCol, 0.98f), segments: 64);

                mb.Flush(mgc);
            }

            public void DrawShockwave(HudMeshBuilder mb, float width, float height)
            {
                if (ShockwaveRemaining <= 0f) return;
                float t = 1f - Mathf.Clamp01(ShockwaveRemaining / 0.42f);
                float ease = 1f - (1f - t) * (1f - t);
                float fade = (1f - t) * (1f - t);
                var sc = new Vector2(ScreenPct.x * 0.01f * width, ScreenPct.y * 0.01f * height);
                Color waveCol = ShockwaveIsWin ? WinCyan : CrimsonAccent;
                float mainR = TargetRadius + ease * 88f;
                float mainW = Mathf.Lerp(5.4f, 1.2f, ease);
                mb.AddRing(sc, mainR, mainW + 6f, WithAlpha(waveCol, 0.28f * fade), segments: 56);
                mb.AddRing(sc, mainR, mainW, WithAlpha(waveCol, 0.96f * fade), segments: 56);
                if (ShockwaveIsWin)
                {
                    mb.AddRing(sc, TargetRadius + ease * 52f, Mathf.Lerp(2.8f, 0.8f, ease), WithAlpha(RingPerfectFlare, 0.88f * fade), segments: 48);
                    float rayIn = Mathf.Lerp(14f, 40f, ease);
                    EmitDiagonalTicks(mb, sc, rayIn, rayIn + Mathf.Lerp(58f, 14f, ease), 2.4f, WithAlpha(RingPerfectFlare, 0.92f * fade));
                }
            }
        }

        readonly GameSettings settings;
        readonly ReticleSlot primary;
        readonly ReticleSlot secondary;
        int lastJudgeSeq;
        bool prevFieldQteActive;
        bool prevKey1Done;
        bool prevKey2Done;

        public LocalIllusionFieldQteView(VisualElement parent, GameSettings settings)
        {
            this.settings = settings;
            primary = new ReticleSlot(parent, "");
            secondary = new ReticleSlot(parent, "-2");
        }

        public bool HasActiveVisual =>
            primary.JudgeFlashRemaining > 0f || secondary.JudgeFlashRemaining > 0f
            || primary.ShockwaveRemaining > 0f || secondary.ShockwaveRemaining > 0f;

        public bool HasShockwave =>
            primary.ShockwaveRemaining > 0f || secondary.ShockwaveRemaining > 0f;

        public void SyncJudgeSeq(int seq) => lastJudgeSeq = seq;

        public void TickTimers(float dt)
        {
            primary.TickTimers(dt);
            secondary.TickTimers(dt);
        }

        public void Update(in LocalIllusionState state, bool active, float pulseClock, out bool triggerWinSlashFlash)
        {
            triggerWinSlashFlash = false;
            bool qteActive = active && state.FieldQteActive;
            bool isDouble = qteActive && state.FieldQteExpectedKey2 != QteKey.None;

            // Project live world anchors first so any judge shockwave fires at the exact ring screen position.
            if (qteActive)
            {
                Vector2 p1 = ProjectAnchor(state.FieldQteHasWorldAnchor, state.FieldQteWorldAnchor,
                    isDouble ? new Vector2(36f, 30f) : new Vector2(50f, 30f), isDouble);
                if (isDouble)
                {
                    Vector2 p2 = ProjectAnchor(state.FieldQteHasWorldAnchor2, state.FieldQteWorldAnchor2,
                        new Vector2(64f, 30f), isDouble: true);
                    float dx = p2.x - p1.x;
                    if (Mathf.Abs(dx) < MinDualHorizontalSepPct)
                    {
                        float sign = dx >= 0f ? 1f : -1f;
                        float midX = Mathf.Clamp((p1.x + p2.x) * 0.5f, 30f, 70f);
                        p1.x = midX - sign * (MinDualHorizontalSepPct * 0.5f);
                        p2.x = midX + sign * (MinDualHorizontalSepPct * 0.5f);
                    }
                    primary.ScreenPct = p1;
                    secondary.ScreenPct = p2;
                }
                else
                {
                    primary.ScreenPct = p1;
                }
            }

            // Detect individual partial parries during an open Double QTE (before final QteJudgeSeq bump).
            if (isDouble && prevFieldQteActive && state.FieldQteJudgeSeq == lastJudgeSeq)
            {
                if (state.FieldQteKey1Done && !prevKey1Done)
                {
                    primary.TriggerJudge("ОТРАЖЕНО!", win: true, flashDuration: 0.56f);
                    triggerWinSlashFlash = true;
                }
                if (state.FieldQteKey2Done && !prevKey2Done)
                {
                    secondary.TriggerJudge("ОТРАЖЕНО!", win: true, flashDuration: 0.56f);
                    triggerWinSlashFlash = true;
                }
            }

            // Detect final QTE resolution (win / wrong key / timeout).
            if (active && state.FieldQteJudgeSeq != lastJudgeSeq)
            {
                lastJudgeSeq = state.FieldQteJudgeSeq;
                if (state.FieldQteLastJudge != QteJudge.None)
                {
                    bool win = state.FieldQteLastJudge == QteJudge.Perfect || state.FieldQteLastJudge == QteJudge.Good;
                    string label = win
                        ? "ОТРАЖЕНО!"
                        : (state.FieldQteLastJudge == QteJudge.WrongKey ? "ОШИБКА!" : "ПРОБИТ!");
                    if (win) triggerWinSlashFlash = true;

                    if (isDouble)
                    {
                        if (win)
                        {
                            if (!prevKey1Done) primary.TriggerJudge(label, win: true);
                            if (!prevKey2Done) secondary.TriggerJudge(label, win: true);
                        }
                        else
                        {
                            if (!state.FieldQteKey1Done) primary.TriggerJudge(label, win: false);
                            if (!state.FieldQteKey2Done) secondary.TriggerJudge(label, win: false);
                            if (state.FieldQteKey1Done && state.FieldQteKey2Done)
                                primary.TriggerJudge(label, win: false);
                        }
                    }
                    else
                    {
                        primary.TriggerJudge(label, win);
                    }
                }
            }

            prevFieldQteActive = qteActive;
            prevKey1Done = qteActive && state.FieldQteKey1Done;
            prevKey2Done = qteActive && state.FieldQteKey2Done;

            bool open = qteActive && state.FieldQteProgress < 0.999f;
            bool showRing1 = open && !state.FieldQteKey1Done && state.FieldQteExpectedKey != QteKey.None;
            bool showRing2 = open && isDouble && !state.FieldQteKey2Done;
            string caption = isDouble && showRing1 && showRing2 ? "ПАРИРУЙ ×2!" : "ПАРИРУЙ!";

            UpdateSlot(primary, showRing1, state.FieldQteExpectedKey, state.FieldQteProgress, state.FieldQteSweetSpot, caption, pulseClock);
            UpdateSlot(secondary, showRing2, state.FieldQteExpectedKey2, state.FieldQteProgress, state.FieldQteSweetSpot, caption, pulseClock);
        }

        public void DrawShockwaves(HudMeshBuilder mb, float width, float height)
        {
            primary.DrawShockwave(mb, width, height);
            secondary.DrawShockwave(mb, width, height);
        }

        public void Hide()
        {
            prevFieldQteActive = false;
            prevKey1Done = false;
            prevKey2Done = false;
            primary.Hide();
            secondary.Hide();
        }

        public void Dispose()
        {
            primary.Dispose();
            secondary.Dispose();
        }

        void UpdateSlot(ReticleSlot slot, bool showRing, QteKey expectedKey, float progress, float sweetSpot, string caption, float pulseClock)
        {
            bool showAnchor = showRing || slot.JudgeFlashRemaining > 0f;
            if (!showAnchor)
            {
                if (slot.Anchor.style.display != DisplayStyle.None)
                    slot.Anchor.style.display = DisplayStyle.None;
                slot.RingVisible = false;
                return;
            }

            if (slot.Anchor.style.display != DisplayStyle.Flex)
                slot.Anchor.style.display = DisplayStyle.Flex;

            slot.Anchor.style.left = Length.Percent(slot.ScreenPct.x);
            slot.Anchor.style.top = Length.Percent(slot.ScreenPct.y);

            slot.RingVisible = showRing;
            slot.Progress = showRing ? progress : 1f;
            slot.SweetSpot = sweetSpot;
            slot.RingCanvas.MarkDirtyRepaint();

            if (showRing)
            {
                string keyLabel = FormatQteKeyLabel(expectedKey);
                if (!string.Equals(slot.ShownKeyText, keyLabel, StringComparison.Ordinal))
                {
                    slot.ShownKeyText = keyLabel;
                    slot.KeyLabel.text = keyLabel;
                    slot.KeyLabel.style.fontSize = keyLabel.Length <= 1 ? 26f : (keyLabel.Length <= 3 ? 18f : 13f);
                }

                bool inSweet = Mathf.Abs(slot.Progress - slot.SweetSpot) <= 0.14f;
                bool late = slot.Progress > slot.SweetSpot + 0.16f;
                slot.KeyLabel.style.color = inSweet
                    ? RingPerfectFlare
                    : (late ? CrimsonSoft : Color.white);
                float keyScale = inSweet ? (1.07f + 0.04f * Mathf.Sin(pulseClock * 22f)) : 1.0f;
                slot.KeyLabel.style.scale = new Scale(new Vector3(keyScale, keyScale, 1f));
                slot.KeyLabel.style.display = DisplayStyle.Flex;

                slot.CaptionLabel.text = caption;
                slot.CaptionLabel.style.color = CrimsonSoft;
                slot.CaptionLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                slot.KeyLabel.style.display = DisplayStyle.None;
                slot.CaptionLabel.style.display = DisplayStyle.None;
            }

            if (slot.JudgeFlashRemaining <= 0f && slot.JudgeLabel.style.display != DisplayStyle.None)
                slot.JudgeLabel.style.display = DisplayStyle.None;
        }

        static Vector2 ProjectAnchor(bool hasAnchor, Vec2 worldAnchor, Vector2 fallbackPct, bool isDouble)
        {
            if (!hasAnchor) return fallbackPct;
            var cam = HudChrome.MainCamera;
            if (cam == null) return fallbackPct;
            var wPos = WorldScale.ToWorld(worldAnchor) + Vector3.up * 1.05f;
            var vp = cam.WorldToViewportPoint(wPos);
            if (vp.z <= 0.1f) return fallbackPct;
            float minX = isDouble ? 18f : 24f;
            float maxX = isDouble ? 82f : 76f;
            float maxY = isDouble ? 46f : 44f;
            return new Vector2(
                Mathf.Clamp(vp.x * 100f, minX, maxX),
                Mathf.Clamp((1f - vp.y) * 100f - 14f, 20f, maxY));
        }

        static Label CreateQteLabel(float fontSize, float letterSpacing, Color color, float outlineW)
        {
            var lbl = new Label { pickingMode = PickingMode.Ignore };
            lbl.style.position = Position.Absolute;
            lbl.style.fontSize = fontSize;
            if (letterSpacing > 0f) lbl.style.letterSpacing = letterSpacing;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = color;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.unityTextOutlineWidth = outlineW;
            lbl.style.unityTextOutlineColor = DarkOutline;
            return lbl;
        }

        static void EmitDiagonalTicks(HudMeshBuilder mb, Vector2 c, float rIn, float rOut, float width, Color col)
        {
            const float D = 0.70710678f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    mb.AddLine(c + new Vector2(sx * D * rIn, sy * D * rIn), c + new Vector2(sx * D * rOut, sy * D * rOut), width, col);
        }

        string FormatQteKeyLabel(QteKey key) => key switch
        {
            QteKey.Q => FormatBind(0, null, "Q"),
            QteKey.W => FormatBind(1, null, "W"),
            QteKey.E => FormatBind(2, null, "E"),
            QteKey.D => FormatBind(3, null, "D"),
            QteKey.F => FormatBind(4, null, "F"),
            QteKey.R => FormatBind(5, null, "R"),
            QteKey.T => FormatBind(6, null, "T"),
            QteKey.Space => FormatBind(-1, ActionBinding.CameraCenter, "SPACE"),
            QteKey.C => FormatBind(-1, ActionBinding.RemovePortal, "C"),
            _ => "?",
        };

        string FormatBind(int slot, ActionBinding? action, string fallback)
        {
            var s = settings ?? GameSettings.Current;
            if (s == null) return fallback;
            string lbl = action.HasValue ? s.GetActionBind(action.Value).FormatShort() : s.GetSlotBind(slot).FormatShort();
            return string.IsNullOrEmpty(lbl) ? fallback : lbl;
        }

        static Color WithAlpha(Color c, float a) => LocalIllusionTsukihimeRenderer.WithAlpha(c, a);
    }
}
