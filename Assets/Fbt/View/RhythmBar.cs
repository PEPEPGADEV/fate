using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// The rhythm scale of the player's own hero (<see cref="IRhythmScale"/>), above the status effects of the hero panel:
    /// the needle runs left to right over the zone (right to left on a backward scale), the rounds left sit in the drum at the left end.
    /// Two chains waiting at once get a half-height zone each, marked with the key that is judged by it.
    /// At rest it stays on screen, dim and grey, with the rounds; the number of golden presses in a row beside it is lit from x2.
    /// </summary>
    internal sealed class RhythmBar : VisualElement
    {
        const string ShownClass = "has-rhythm", IdleClass = "idle", LitClass = "lit";

        // Pixels of the art; the element shows the whole frame at its own width.
        const float FrameWidth = 1885f, FrameHeight = 172f, Axis = 85f, TrackFrom = 174f, TrackLength = 1533f;
        const float ZonePad = 20f, ZoneWidth = 327f, NeedleWidth = 22f;
        const float ZoneLeftCap = 90f, ZoneRightCap = 65f; // the ends of the case keep their shape, only the middle stretches
        const int Sockets = 10;
        const float DrumX = 84f, SocketRadius = 41.5f, RoundSize = 26f;
        const float StarWidth = 420f, StarHeight = 300f;
        // Two zones: their height and how far their middles stand from the axis.
        const float LaneScale = 0.46f, LaneOffset = 25f;

        /// <summary>How long a press on the beat stays on screen after the scale has stopped.</summary>
        const float FlashSeconds = 0.28f;

        static readonly string[] ArtPaths =
        {
            "Hud/rhythm_frame", "Hud/rhythm_round", "Hud/rhythm_zone_lit", "Hud/rhythm_zone_dry",
            "Hud/rhythm_zone_late", "Hud/rhythm_zone", "Hud/rhythm_star", "Hud/rhythm_needle",
        };
        static Texture2D Art(int index) => HudAssets.LoadTexture(ArtPaths[index]);

        readonly VisualElement host;
        readonly Label key, secondKey; // under the lower zone and over the upper one
        readonly VisualElement picture; // apart from the labels: the grey filter of rest must not touch them
        readonly Label streak;
        RhythmScaleState shown;
        Ability flashSlot;
        bool running, visibleNow, idle;
        int shownStreak = -1;
        float flash = -1f; // seconds since the press on the beat, -1 = none
        int pendingUnitId = -1;
        float pendingRemaining;
        bool pendingInZone, localFlashActive;
        RhythmScaleState pendingState;

        public RhythmBar(VisualElement host)
        {
            this.host = host;
            pickingMode = PickingMode.Ignore;
            AddToClassList("rhythm-bar");
            picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("rhythm-picture");
            picture.generateVisualContent += Draw;
            Add(picture);
            key = AddKey("lower");
            secondKey = AddKey("upper");
            streak = new Label { pickingMode = PickingMode.Ignore };
            streak.AddToClassList("rhythm-streak");
            Add(streak);
            host?.Add(this);
        }

        Label AddKey(string lane)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("keycap");
            label.AddToClassList("rhythm-key");
            label.AddToClassList(lane);
            Add(label);
            return label;
        }

        void SyncKey(Label label, Ability slot, float from, float to, Func<Ability, string> keyOf)
        {
            string text = slot != null && (flash < 0f || slot == flashSlot) ? keyOf?.Invoke(slot) : null;
            label.EnableInClassList("shown", !string.IsNullOrEmpty(text));
            if (string.IsNullOrEmpty(text)) return;
            if (label.text != text) label.text = text;
            label.style.left = Length.Percent(100f * X((from + to) * 0.5f) / FrameWidth);
        }

        // A backward needle is the same scale in a mirror.
        float X(float at) => TrackFrom + TrackLength * Mathf.Clamp01((shown.Reversed ? shown.Length - at : at) / shown.Length);

        public void NotifyLocalPress(int unitId, in RhythmScaleState state, Ability matchedSlot, bool inZone, float holdSeconds)
        {
            pendingUnitId = unitId;
            pendingState = state;
            pendingInZone = inZone;
            pendingRemaining = Mathf.Clamp(holdSeconds, 0.08f, 0.65f);
            shown = state;
            if (inZone)
            {
                flash = 0f;
                flashSlot = matchedSlot;
                localFlashActive = true;
            }
            else
            {
                flash = -1f;
                localFlashActive = false;
            }
            if (visibleNow)
            {
                idle = false;
                picture.EnableInClassList(IdleClass, false);
                picture.MarkDirtyRepaint();
            }
        }

        static bool IsSameScale(in RhythmScaleState a, in RhythmScaleState b) =>
            a.Slot == b.Slot && a.SecondSlot == b.SecondSlot
            && a.Reversed == b.Reversed
            && Mathf.Abs(a.ZoneStart - b.ZoneStart) <= 1e-3f
            && Mathf.Abs(a.SecondStart - b.SecondStart) <= 1e-3f
            && Mathf.Abs(a.Length - b.Length) <= 1e-3f
            && b.Position >= a.Position - 0.04f;

        public void Sync(Unit hero, bool hidden, Func<Ability, string> keyOf, bool paused = false, float subTicks = 0f)
        {
            bool show = RhythmScaleState.TryFind(hero, out var state, out bool runs, paused ? 0f : subTicks) && !hidden && state.Length > 0f;
            bool alive = show && hero.IsAlive;
            runs &= alive;

            if (pendingRemaining > 0f)
            {
                if (!alive || hero.Id != pendingUnitId)
                {
                    pendingRemaining = 0f;
                    pendingUnitId = -1;
                    localFlashActive = false;
                }
                else
                {
                    if (!paused) pendingRemaining = Mathf.Max(0f, pendingRemaining - Time.deltaTime);
                    if (!runs)
                    {
                        pendingRemaining = 0f;
                        // Server confirmed the scale closed: drop speculative golden flash only if server registered a miss.
                        if (localFlashActive && RhythmScaleState.StrikingOnBeat(hero) == null && state.Streak == 0)
                        {
                            flash = -1f;
                            localFlashActive = false;
                        }
                    }
                    else if (!IsSameScale(pendingState, state))
                    {
                        pendingRemaining = 0f;
                        localFlashActive = false;
                    }
                }
            }

            if (pendingRemaining > 0f)
            {
                if (pendingInZone && flash >= 0f)
                {
                    if (!paused) flash += Time.deltaTime;
                    if (flash >= FlashSeconds)
                    {
                        flash = -1f;
                        localFlashActive = false;
                    }
                }
                running = false;
                if (show != visibleNow)
                {
                    visibleNow = show;
                    host?.EnableInClassList(ShownClass, show);
                }
                if (!show) return;
                idle = false;
                picture.EnableInClassList(IdleClass, false);
                shown = pendingState;
                SyncKey(key, shown.Slot, shown.ZoneStart, shown.ZoneEnd, keyOf);
                SyncKey(secondKey, shown.SecondSlot, shown.SecondStart, shown.SecondEnd, keyOf);
                picture.MarkDirtyRepaint();
                return;
            }

            if (runs)
            {
                flash = -1f; // the next scale matters more than the last press
                localFlashActive = false;
            }
            else if (running && alive && RhythmScaleState.StrikingOnBeat(hero) is Ability struck)
            {
                if (!localFlashActive || flash < 0f)
                {
                    flash = 0f;
                    flashSlot = struck;
                }
                localFlashActive = false;
            }
            else if (flash >= 0f)
            {
                if (!paused) flash += Time.deltaTime;
                if (!alive || flash >= FlashSeconds)
                {
                    flash = -1f;
                    localFlashActive = false;
                }
            }
            running = runs;

            if (show != visibleNow)
            {
                visibleNow = show;
                host?.EnableInClassList(ShownClass, show);
            }
            if (!show) return;
            if (shownStreak != state.Streak)
            {
                shownStreak = state.Streak;
                streak.text = "×" + shownStreak;
                streak.EnableInClassList(LitClass, shownStreak >= 2);
            }
            bool rests = !runs && flash < 0f;
            bool same = rests && idle && shown.Rounds == state.Rounds;
            idle = rests;
            if (same) return;
            picture.EnableInClassList(IdleClass, idle);
            if (runs || idle) shown = state;
            SyncKey(key, shown.Slot, shown.ZoneStart, shown.ZoneEnd, keyOf);
            SyncKey(secondKey, shown.SecondSlot, shown.SecondStart, shown.SecondEnd, keyOf);
            picture.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = picture.contentRect;
            if (r.width <= 20f || !(shown.Length > 0f)) return;
            float k = r.width / FrameWidth;
            void Put(int index, float x, float y, float width, float height, float alpha = 1f, float light = 1f) =>
                Quad(ctx, Art(index), new Rect(r.x + x * k, r.y + y * k, width * k, height * k), alpha, light);

            bool hit = flash >= 0f;
            Put(0, 0f, 0f, FrameWidth, FrameHeight);
            int rounds = Mathf.Min(Sockets, shown.Rounds - (hit ? 1 : 0));
            float opens = shown.HasSecond ? Mathf.Min(shown.ZoneStart, shown.SecondStart) : shown.ZoneStart;
            float lit = hit || idle || shown.Position >= opens - 1e-4f ? 1f : 0.6f; // dim until the zone opens
            for (int i = 0; i < rounds; i++)
            {
                float angle = 2f * Mathf.PI * i / Sockets;
                Put(1, DrumX + Mathf.Sin(angle) * SocketRadius - RoundSize * 0.5f, Axis - Mathf.Cos(angle) * SocketRadius - RoundSize * 0.5f, RoundSize, RoundSize, 1f, lit);
            }

            if (idle) return;

            if (!shown.HasSecond) Zone(shown.ZoneStart, shown.ZoneEnd, shown.InZone, Axis, 1f);
            else
            {
                if (!hit || flashSlot == shown.SecondSlot) Zone(shown.SecondStart, shown.SecondEnd, shown.InSecond, Axis - LaneOffset, LaneScale);
                if (!hit || flashSlot == shown.Slot) Zone(shown.ZoneStart, shown.ZoneEnd, shown.InZone, Axis + LaneOffset, LaneScale);
            }
            Put(7, X(shown.Position) - NeedleWidth * 0.5f, 0f, NeedleWidth, FrameHeight);

            void Zone(float start, float end, bool inZone, float middle, float tall)
            {
                float from = X(shown.Reversed ? end : start), to = X(shown.Reversed ? start : end);
                // The edges of the art stay outside the zone, so the press window is exactly its body.
                float caps = Mathf.Min(tall, (to - from) / (ZoneWidth - 2f * ZonePad));
                float left = from - ZonePad * caps, right = to + ZonePad * caps;
                float leftEnd = left + ZoneLeftCap * caps, rightEnd = right - ZoneRightCap * caps;
                // An empty drum (dry) dims the zone only until it opens: the press counts all the same.
                int index = hit || inZone ? 2 : !shown.Loaded ? 3
                    : shown.Position > end ? 4 : 5;
                Slice(left, leftEnd, 0f, ZoneLeftCap);
                Slice(leftEnd, rightEnd, ZoneLeftCap, ZoneWidth - ZoneRightCap);
                Slice(rightEnd, right, ZoneWidth - ZoneRightCap, ZoneWidth);
                void Slice(float x0, float x1, float u0, float u1) =>
                    Quad(ctx, Art(index), new Rect(r.x + x0 * k, r.y + (middle - Axis * tall) * k, (x1 - x0) * k, FrameHeight * tall * k), 1f, 1f, u0 / ZoneWidth, u1 / ZoneWidth);

                float glow = hit ? 1f - flash / FlashSeconds : inZone ? 0.45f : 0f;
                if (glow <= 0f) return;
                float scale = (hit ? 1f + 0.35f * flash / FlashSeconds : 0.7f) * (tall < 1f ? 0.7f : 1f);
                Put(6, (from + to) * 0.5f - StarWidth * 0.5f * scale, middle - StarHeight * 0.5f * scale, StarWidth * scale, StarHeight * scale, Mathf.Min(1f, glow * 1.3f));
            }
        }

        static void Quad(MeshGenerationContext ctx, Texture2D texture, Rect rect, float alpha, float light, float u0 = 0f, float u1 = 1f)
        {
            if (texture == null || !(rect.width > 0f)) return;
            var mesh = ctx.Allocate(4, 6, texture);
#pragma warning disable CS0618
            var uv = mesh.uvRegion;
#pragma warning restore CS0618
            float uLeft = Mathf.Lerp(uv.xMin, uv.xMax, u0), uRight = Mathf.Lerp(uv.xMin, uv.xMax, u1);
            byte grey = (byte)(255f * light);
            var tint = new Color32(grey, grey, grey, (byte)(255f * Mathf.Clamp01(alpha)));
            Corner(rect.xMin, rect.yMin, uLeft, uv.yMax);
            Corner(rect.xMax, rect.yMin, uRight, uv.yMax);
            Corner(rect.xMax, rect.yMax, uRight, uv.yMin);
            Corner(rect.xMin, rect.yMax, uLeft, uv.yMin);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(1);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(0);
            mesh.SetNextIndex(2);
            mesh.SetNextIndex(3);

            void Corner(float x, float y, float u, float v) =>
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = tint, uv = new Vector2(u, v) });
        }
    }
}
