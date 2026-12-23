using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic, pointer-transparent screen-edge crimson heartbeat direction indicator
    /// for off-screen Round 10 Mansion Event ally heartbeat echoes (<see cref="TohnoMansionHeartbeatView"/>).
    /// Renders a Tsukihime blood-scarlet directional chevron, twin lub-dub pulse rings, and a compact
    /// ECG spike along the padded screen border whenever an active heartbeat echo falls outside the viewport.
    /// </summary>
    internal sealed class MansionHeartbeatEdgeOverlay
    {
        struct EdgeMarker
        {
            public Vector2 ScreenNorm;
            public float Alpha;
            public float BeatPulse;
            public float Wave1Prog;
            public float Wave1Alpha;
            public float Wave2Prog;
            public float Wave2Alpha;
            public float ProxWeight;
        }

        static readonly Color DarkOutline = new Color(0.025f, 0.008f, 0.016f, 0.96f);
        static readonly Color VenousWash = new Color(0.42f, 0.008f, 0.024f, 1f);
        static readonly Color CrimsonBody = new Color(0.92f, 0.055f, 0.125f, 1f);
        static readonly Color ScarletCore = new Color(1.00f, 0.34f, 0.38f, 1f);
        static readonly Color RoseSpark = new Color(1.00f, 0.72f, 0.74f, 1f);

        readonly VisualElement canvas;
        readonly List<EdgeMarker> markers = new List<EdgeMarker>(TohnoMansionEventState.MaxHeartbeatPingSlots);
        readonly Vector2[] ecgPts = new Vector2[6];
        readonly HudMeshBuilder mb = new HudMeshBuilder();

        public MansionHeartbeatEdgeOverlay(VisualElement hudRoot)
        {
            if (hudRoot == null) return;
            canvas = new VisualElement { name = "mansion-heartbeat-edge-overlay", pickingMode = PickingMode.Ignore };
            canvas.style.position = Position.Absolute;
            canvas.style.left = 0;
            canvas.style.right = 0;
            canvas.style.top = 0;
            canvas.style.bottom = 0;
            canvas.style.display = DisplayStyle.None;
            canvas.generateVisualContent += OnGenerateVisualContent;
            hudRoot.Add(canvas);
        }

        public void Dispose()
        {
            markers.Clear();
            if (canvas != null)
            {
                canvas.generateVisualContent -= OnGenerateVisualContent;
                canvas.RemoveFromHierarchy();
            }
        }

        public void Update(Simulation world, Unit ownUnit, bool suppress)
        {
            if (canvas == null) return;
            markers.Clear();

            var pings = TohnoMansionHeartbeatView.ActiveEdgePings;
            var cam = HudChrome.MainCamera;
            if (suppress || world == null || ownUnit == null || cam == null
                || !world.Rounds.TohnoMansionEvent.Active || world.Rounds.TohnoMansionEvent.FinaleActive
                || pings == null || pings.Count == 0)
            {
                Hide();
                return;
            }

            Vector3 refPos = ownUnit.IsAlive ? WorldScale.ToWorld(ownUnit.Position) : cam.transform.position;
            for (int i = 0; i < pings.Count; i++)
            {
                var p = pings[i];
                var vp = cam.WorldToViewportPoint(p.WorldPos + Vector3.up * 1.0f);
                bool behind = vp.z < 0f;
                float sx = behind ? (1f - vp.x) : vp.x;
                float sy = 1f - (behind ? (1f - vp.y) : vp.y);

                // Only draw edge indicators for pings outside the visible viewport.
                bool offscreen = behind || sx < 0.04f || sx > 0.96f || sy < 0.06f || sy > 0.90f;
                if (!offscreen) continue;

                float distM = Vector3.Distance(refPos, p.WorldPos);
                float prox = Mathf.Lerp(0.80f, 1.08f, 1f - Mathf.Clamp01((distM - 12f) / 48f));
                markers.Add(new EdgeMarker
                {
                    ScreenNorm = new Vector2(sx, sy),
                    Alpha = p.Alpha,
                    BeatPulse = p.BeatPulse,
                    Wave1Prog = p.Wave1Prog,
                    Wave1Alpha = p.Wave1Alpha,
                    Wave2Prog = p.Wave2Prog,
                    Wave2Alpha = p.Wave2Alpha,
                    ProxWeight = prox,
                });
            }

            if (markers.Count == 0)
            {
                Hide();
                return;
            }

            if (canvas.style.display != DisplayStyle.Flex)
                canvas.style.display = DisplayStyle.Flex;
            canvas.MarkDirtyRepaint();
        }

        void Hide()
        {
            if (canvas != null && canvas.style.display != DisplayStyle.None)
                canvas.style.display = DisplayStyle.None;
        }

        void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            if (markers.Count == 0) return;
            var r = canvas.contentRect;
            float w = r.width;
            float h = r.height;
            if (w < 120f || h < 120f) return;

            mb.Clear();
            var center = new Vector2(w * 0.5f, h * 0.5f);
            float marginLeft = 48f;
            float marginRight = 48f;
            float marginTop = 76f;
            float marginBottom = 114f;
            float minX = marginLeft;
            float maxX = Mathf.Max(minX + 10f, w - marginRight);
            float minY = marginTop;
            float maxY = Mathf.Max(minY + 10f, h - marginBottom);

            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                float a = Mathf.Clamp01(m.Alpha * m.ProxWeight);
                if (a <= 0.01f && m.Wave1Alpha <= 0.01f && m.Wave2Alpha <= 0.01f) continue;

                var targetPx = new Vector2(m.ScreenNorm.x * w, m.ScreenNorm.y * h);
                var delta = targetPx - center;
                float len = delta.magnitude;
                var dir = len > 1e-3f ? delta / len : Vector2.right;
                var perp = new Vector2(-dir.y, dir.x);

                // Ray-intersect from screen center to padded safe perimeter (keeps clear of top bar & bottom skill dock).
                float tx = dir.x > 1e-4f ? (maxX - center.x) / dir.x
                    : (dir.x < -1e-4f ? (minX - center.x) / dir.x : 1e6f);
                float ty = dir.y > 1e-4f ? (maxY - center.y) / dir.y
                    : (dir.y < -1e-4f ? (minY - center.y) / dir.y : 1e6f);
                float tEdge = Mathf.Max(0f, Mathf.Min(tx, ty));
                var pos = center + dir * tEdge;

                float pulse = m.BeatPulse;
                float scale = m.ProxWeight * (1.0f + 0.14f * pulse);

                // 1. Soft blood-crimson glow backing behind the edge chevron.
                mb.AddDisc(pos, (30f + 10f * pulse) * scale, WithAlpha(VenousWash, a * (0.28f + 0.16f * pulse)), segments: 20);
                mb.AddDisc(pos, (16f + 6f * pulse) * scale, WithAlpha(CrimsonBody, a * (0.24f + 0.22f * pulse)), segments: 18);

                // 2. Twin lub-dub expanding Mystic Eyes heartbeat pulse rings synced with the 3D echo.
                DrawWaveRing(pos, m.Wave1Prog, m.Wave1Alpha * m.ProxWeight, 44f * m.ProxWeight, 2.2f);
                DrawWaveRing(pos, m.Wave2Prog, m.Wave2Alpha * m.ProxWeight * 0.90f, 34f * m.ProxWeight, 1.8f);

                // 3. Directional Tsukihime crimson chevron pointing straight toward the unseen ally.
                var tip = pos + dir * (16.5f * scale);
                var wingL = pos - dir * (6.5f * scale) + perp * (13.5f * scale);
                var wingR = pos - dir * (6.5f * scale) - perp * (13.5f * scale);

                // Dark obsidian shadow chevron for clean separation over both dark fog and Phase 2 fire.
                mb.AddChevron(wingL, tip, wingR, 6.2f * scale, WithAlpha(DarkOutline, a * 0.88f));
                mb.AddChevron(wingL, tip, wingR, 3.4f * scale, WithAlpha(CrimsonBody, a * 0.98f));
                var innerTip = pos + dir * (14.0f * scale);
                var innerL = pos - dir * (4.5f * scale) + perp * (10.5f * scale);
                var innerR = pos - dir * (4.5f * scale) - perp * (10.5f * scale);
                mb.AddChevron(innerL, innerTip, innerR, 1.6f * scale, WithAlpha(Color.Lerp(ScarletCore, RoseSpark, pulse), a * (0.82f + 0.18f * pulse)));

                // 4. Center Death-Point crimson diamond + subtle ECG heartbeat pulse tucked behind the chevron.
                var corePos = pos - dir * (2.5f * scale);
                mb.AddDiamond(corePos, (5.2f + 1.4f * pulse) * scale, WithAlpha(DarkOutline, a * 0.85f));
                mb.AddDiamond(corePos, (3.4f + 1.1f * pulse) * scale, WithAlpha(Color.Lerp(CrimsonBody, RoseSpark, 0.45f + 0.50f * pulse), a));

                var ecgCenter = pos - dir * (16.5f * scale);
                float span = 12.0f * scale;
                float amp = (6.8f + 3.2f * pulse) * scale;
                ecgPts[0] = ecgCenter - perp * span;
                ecgPts[1] = ecgCenter - perp * (span * 0.42f);
                ecgPts[2] = ecgCenter - perp * (span * 0.14f) + dir * amp;
                ecgPts[3] = ecgCenter + perp * (span * 0.18f) - dir * (amp * 0.65f);
                ecgPts[4] = ecgCenter + perp * (span * 0.46f);
                ecgPts[5] = ecgCenter + perp * span;
                mb.AddPolyline(ecgPts, 0, 6, 3.2f, WithAlpha(DarkOutline, a * 0.72f));
                mb.AddPolyline(ecgPts, 0, 6, 1.6f, WithAlpha(Color.Lerp(CrimsonBody, ScarletCore, pulse), a * 0.92f));
            }

            mb.Flush(mgc);
        }

        void DrawWaveRing(Vector2 center, float prog, float alpha, float maxRadius, float width)
        {
            if (prog <= 0.005f || alpha <= 0.005f) return;
            float inv = 1f - Mathf.Clamp01(prog);
            float eased = 1f - inv * inv;
            float rad = Mathf.Lerp(10f, maxRadius, eased);
            float w = Mathf.Lerp(width * 1.35f, width * 0.55f, eased);
            mb.AddRing(center, rad, w + 2.8f, WithAlpha(VenousWash, alpha * 0.42f), segments: 28);
            mb.AddRing(center, rad, w, WithAlpha(ScarletCore, alpha * 0.92f), segments: 28);
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
    }
}
