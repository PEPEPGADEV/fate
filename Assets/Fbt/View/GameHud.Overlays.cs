using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class GameHud
    {
        static GameHud activeHud;
        Color flashStart, flashEnd;
        float flashElapsed, flashDuration;
        float memeFlashElapsed, memeFlashDuration;
        Texture2D memeFlashTex;

        readonly List<ProjectedArc> cachedStaticZoneArcs = new List<ProjectedArc>(4);
        readonly List<Vector2> cachedStaticZonePoints = new List<Vector2>(128);
        bool staticZonesValid;
        Matrix4x4 cachedWorldToCam, cachedProj;
        Vector2 cachedOverlaySize;
        int cachedScreenW, cachedScreenH;
        MapWorld cachedMapWorld;
        bool cachedHasCap, cachedCapActive;
        System.Numerics.Vector2 cachedCapCenter;
        float cachedCapRadius;
        float displayedCapRadius;
        Color32 cachedCapColor;
        readonly List<ProjectedArc> cachedWardArcs = new List<ProjectedArc>(8);
        readonly List<Vector2> cachedWardPoints = new List<Vector2>(256);
        bool wardCacheValid;
        Matrix4x4 cachedWardWorldToCam, cachedWardProj;
        Vector2 cachedWardOverlaySize;
        int cachedWardScreenW, cachedWardScreenH;
        MapWorld cachedWardMapWorld;
        ulong cachedWardSig;
        int cachedWardCount;
        static readonly Color SentryWardRingColor = new Color(0.32f, 0.82f, 1f, 0.42f);
        VisualElement hashedOverlayElement;
        ulong lastOverlayHash;

        internal static void TriggerScreenFlash(Color startColor, Color endColor, float duration)
        {
            if (activeHud == null || duration <= 0f) return;
            activeHud.flashStart = startColor;
            activeHud.flashEnd = endColor;
            activeHud.flashElapsed = 0f;
            activeHud.flashDuration = duration;
        }

        internal static void TriggerMemeFlash(string resourcesPath, float duration = 0.72f)
        {
            if (activeHud == null || activeHud.memeFlashOverlay == null || duration <= 0f || string.IsNullOrEmpty(resourcesPath)) return;
            var tex = Resources.Load<Texture2D>(resourcesPath);
            if (tex == null) return;
            activeHud.memeFlashTex = tex;
            activeHud.memeFlashElapsed = 0f;
            activeHud.memeFlashDuration = duration;
            activeHud.memeFlashOverlay.style.backgroundImage = new StyleBackground(tex);
            activeHud.memeFlashOverlay.BringToFront();
            HudChrome.SetDisplay(activeHud.memeFlashOverlay, DisplayStyle.Flex);
            activeHud.memeFlashOverlay.style.opacity = 0.94f;
            activeHud.memeFlashOverlay.style.scale = new Scale(new Vector3(1.12f, 1.12f, 1f));
        }

        internal static void ClearScreenFlash()
        {
            if (activeHud == null) return;
            activeHud.flashDuration = 0f;
            activeHud.memeFlashDuration = 0f;
            HudChrome.SetDisplay(activeHud.screenFlash, DisplayStyle.None);
            HudChrome.SetDisplay(activeHud.memeFlashOverlay, DisplayStyle.None);
            ClearGlassShatter();
        }

        void UpdateMemeFlash()
        {
            if (memeFlashOverlay == null) return;
            if (memeFlashDuration <= 0f)
            {
                HudChrome.SetDisplay(memeFlashOverlay, DisplayStyle.None);
                return;
            }
            if (!VfxPlayer.Paused) memeFlashElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(memeFlashElapsed / memeFlashDuration);
            if (t >= 1f)
            {
                memeFlashDuration = 0f;
                HudChrome.SetDisplay(memeFlashOverlay, DisplayStyle.None);
                return;
            }
            HudChrome.SetDisplay(memeFlashOverlay, DisplayStyle.Flex);
            float alpha;
            float sc;
            if (t < 0.08f)
            {
                float k = t / 0.08f;
                alpha = Mathf.Lerp(0.35f, 0.96f, k);
                sc = Mathf.Lerp(1.14f, 1.00f, k);
            }
            else if (t < 0.42f)
            {
                float k = (t - 0.08f) / 0.34f;
                alpha = 0.94f;
                sc = Mathf.Lerp(1.00f, 1.04f, k);
            }
            else
            {
                float k = (t - 0.42f) / 0.58f;
                float fade = 1f - k;
                alpha = 0.94f * fade * fade;
                sc = Mathf.Lerp(1.04f, 1.09f, k);
            }
            memeFlashOverlay.style.opacity = alpha;
            memeFlashOverlay.style.scale = new Scale(new Vector3(sc, sc, 1f));
        }

        void UpdateScreenFlash()
        {
            if (screenFlash == null) return;
            if (flashDuration <= 0f)
            {
                HudChrome.SetDisplay(screenFlash, DisplayStyle.None);
                return;
            }
            if (!VfxPlayer.Paused) flashElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(flashElapsed / flashDuration);
            if (t >= 1f)
            {
                flashDuration = 0f;
                HudChrome.SetDisplay(screenFlash, DisplayStyle.None);
                return;
            }
            HudChrome.SetDisplay(screenFlash, DisplayStyle.Flex);
            screenFlash.style.backgroundColor = Color.Lerp(flashStart, flashEnd, t);
        }

        bool TryProjectPoint(Camera cam, Vector3 worldPos, out Vector2 localPoint) =>
            HudChrome.TryWorldToLocal(worldOverlay, cam, worldPos, out localPoint);

        void ProjectWorldOverlays(Simulation world, Simulation remote, Unit own)
        {
            if (worldOverlay?.panel == null) return;
            if (hashedOverlayElement != worldOverlay)
            {
                hashedOverlayElement = worldOverlay;
                hadProjectedOverlay = false;
                lastOverlayHash = 0UL;
                staticZonesValid = false;
                wardCacheValid = false;
            }
            var cam = HudChrome.MainCamera;
            projectedRoutePoints.Clear();
            projectedCirclePoints.Clear();
            projectedCursorPoints.Clear();
            projectedHoverPoints.Clear();
            projectedChevrons.Clear();
            projectedArcs.Clear();
            projectedArcPoints.Clear();
            projectedZoneArcs.Clear();
            projectedZonePoints.Clear();
            projectedClickRings.Clear();
            projectedClickRingPoints.Clear();
            projectedClickArrows.Clear();
            projectedClickDots.Clear();

            float dt = Time.unscaledDeltaTime;
            for (int i = groundClicks.Count - 1; i >= 0; i--)
            {
                var pulse = groundClicks[i];
                pulse.Age += dt;
                if (pulse.Age >= pulse.Duration)
                    groundClicks.RemoveAt(i);
                else
                    groundClicks[i] = pulse;
            }

            if (cam != null && !LobbyBlocking)
            {
                if (world != null && world.Rounds.Enabled)
                    AppendCachedStaticZones(cam, world, own);
                if (world != null && own != null)
                    AppendCachedSentryWards(cam, world, own);

                if (world != null && views != null)
                    ProjectUnitGroundCues(cam, world, remote, own);

                if (net != null && net.ShowHitboxes && world != null)
                    ProjectCombatHitboxes(cam, world, remote, own);

                if (dashRouteSimPoints.Count >= 2)
                {
                    for (int i = 0; i < dashRouteSimPoints.Count; i++)
                    {
                        if (!TryProjectPoint(cam, WorldScale.ToWorld(dashRouteSimPoints[i]), out var pt))
                        {
                            projectedRoutePoints.Clear();
                            break;
                        }
                        projectedRoutePoints.Add(pt);
                    }
                }

                if (hasRangeCircle && rangeOuterRadius > 0f)
                    ProjectClippedCircle(cam, rangeCircleOrigin, rangeOuterRadius, RangeCircleSegments, rangeOuterColor, 1.5f);
                if (hasRangeCircle && rangeCircleRadius > 0f)
                    ProjectCircle(cam, rangeCircleOrigin, rangeCircleRadius, projectedCirclePoints);
                if (hasCursorRing && cursorRingRadius > 0f)
                    ProjectCircle(cam, cursorRingOrigin, cursorRingRadius, projectedCursorPoints);
                ProjectExtraAimOverlays(cam);
                if (hasHoverRing && hoverRingRadius > 0f)
                    ProjectCircle(cam, hoverRingOrigin, hoverRingRadius, projectedHoverPoints);
                if (groundClicks.Count > 0)
                    ProjectGroundClicks(cam);
            }

            bool hasOverlay = projectedChevrons.Count > 0
                || projectedArcs.Count > 0
                || projectedZoneArcs.Count > 0
                || projectedClickRings.Count > 0
                || projectedClickArrows.Count > 0
                || projectedClickDots.Count > 0
                || projectedRoutePoints.Count >= 2
                || projectedCirclePoints.Count >= 3
                || projectedCursorPoints.Count >= 3
                || projectedHoverPoints.Count >= 3;
            if (!hasOverlay && !hadProjectedOverlay) return;
            ulong overlayHash = hasOverlay ? ComputeWorldOverlayHash() : 0UL;
            if (hasOverlay != hadProjectedOverlay || (hasOverlay && overlayHash != lastOverlayHash))
            {
                hadProjectedOverlay = hasOverlay;
                lastOverlayHash = overlayHash;
                worldOverlay.MarkDirtyRepaint();
            }
        }

        void AppendCachedStaticZones(Camera cam, Simulation world, Unit own)
        {
            bool hasCap = world.Rounds.HasCaptureZone;
            if (!hasCap) return;

            var capCenter = world.Rounds.ZoneCenter;
            float targetCapRadius = world.Rounds.ZoneRadius;
            float capRadius = targetCapRadius;
            if (staticZonesValid && cachedHasCap && cachedCapCenter == capCenter
                && Mathf.Abs(displayedCapRadius - targetCapRadius) <= 120f)
            {
                float alpha = 1f - Mathf.Exp(-24f * Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f));
                displayedCapRadius = Mathf.Abs(displayedCapRadius - targetCapRadius) < 0.05f
                    ? targetCapRadius
                    : Mathf.Lerp(displayedCapRadius, targetCapRadius, alpha);
                capRadius = displayedCapRadius;
            }
            else
            {
                displayedCapRadius = targetCapRadius;
            }
            bool capActive = world.Rounds.IsCaptureZoneActive;
            int ownTeam = own != null ? own.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            float ownProg = world.Rounds.ZoneProgressOf(ownTeam);
            float enemyProg = world.Rounds.ZoneProgressOf(1 - ownTeam);
            Color zoneColor = !capActive
                ? new Color(0.76f, 0.80f, 0.86f, 0.42f)
                : world.Rounds.ZoneContested
                    ? new Color(0.98f, 0.84f, 0.28f, 0.72f)
                    : ownProg > enemyProg + 0.01f
                        ? new Color(0.42f, 0.80f, 1f, 0.62f)
                        : enemyProg > ownProg + 0.01f
                            ? new Color(0.98f, 0.42f, 0.38f, 0.62f)
                            : new Color(0.86f, 0.82f, 0.68f, 0.44f);
            Color32 capColor32 = zoneColor;

            var worldToCam = cam.worldToCameraMatrix;
            var proj = cam.projectionMatrix;
            var overlaySize = worldOverlay.contentRect.size;
            int sw = Screen.width, sh = Screen.height;
            var mw = MapWorld.Current;

            if (!staticZonesValid
                || cachedWorldToCam != worldToCam || cachedProj != proj
                || cachedOverlaySize != overlaySize || cachedScreenW != sw || cachedScreenH != sh
                || cachedMapWorld != mw || !cachedHasCap || cachedCapActive != capActive
                || cachedCapCenter != capCenter || cachedCapRadius != capRadius
                || cachedCapColor.r != capColor32.r || cachedCapColor.g != capColor32.g
                || cachedCapColor.b != capColor32.b || cachedCapColor.a != capColor32.a)
            {
                staticZonesValid = true;
                cachedWorldToCam = worldToCam;
                cachedProj = proj;
                cachedOverlaySize = overlaySize;
                cachedScreenW = sw;
                cachedScreenH = sh;
                cachedMapWorld = mw;
                cachedHasCap = true;
                cachedCapActive = capActive;
                cachedCapCenter = capCenter;
                cachedCapRadius = capRadius;
                cachedCapColor = capColor32;

                cachedStaticZoneArcs.Clear();
                cachedStaticZonePoints.Clear();
                if (capActive)
                    ProjectClippedCircleInto(cam, capCenter, capRadius, 64, zoneColor, 2.4f, cachedStaticZoneArcs, cachedStaticZonePoints);
                else
                    ProjectClippedDashedCircleInto(cam, capCenter, capRadius, 32, zoneColor, 1.9f, cachedStaticZoneArcs, cachedStaticZonePoints);
            }

            for (int i = 0; i < cachedStaticZonePoints.Count; i++)
                projectedZonePoints.Add(cachedStaticZonePoints[i]);
            for (int i = 0; i < cachedStaticZoneArcs.Count; i++)
                projectedZoneArcs.Add(cachedStaticZoneArcs[i]);
        }

        void AppendCachedSentryWards(Camera cam, Simulation world, Unit own)
        {
            const ulong fnvOffset = 14695981039346656037UL;
            const ulong fnvPrime = 1099511628211UL;
            ulong sig = fnvOffset;
            int count = 0;
            var units = world.Units;
            int ownTeam = own.Team;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Ward || !u.IsAlive || u.Team != ownTeam) continue;
                var wm = WardModifier.Of(u);
                if (wm == null || wm.TrueSightRadius <= 0f) continue;
                count++;
                unchecked
                {
                    sig = (sig ^ (uint)u.Id) * fnvPrime;
                    sig = (sig ^ (uint)Mathf.RoundToInt(u.Position.X * 16f)) * fnvPrime;
                    sig = (sig ^ (uint)Mathf.RoundToInt(u.Position.Y * 16f)) * fnvPrime;
                    sig = (sig ^ (uint)Mathf.RoundToInt(wm.TrueSightRadius * 16f)) * fnvPrime;
                }
            }
            if (count == 0)
            {
                if (cachedWardCount != 0)
                {
                    cachedWardCount = 0;
                    cachedWardArcs.Clear();
                    cachedWardPoints.Clear();
                    wardCacheValid = false;
                }
                return;
            }

            var worldToCam = cam.worldToCameraMatrix;
            var proj = cam.projectionMatrix;
            var overlaySize = worldOverlay.contentRect.size;
            int sw = Screen.width, sh = Screen.height;
            var mw = MapWorld.Current;

            if (!wardCacheValid
                || cachedWardCount != count || cachedWardSig != sig
                || cachedWardWorldToCam != worldToCam || cachedWardProj != proj
                || cachedWardOverlaySize != overlaySize || cachedWardScreenW != sw || cachedWardScreenH != sh
                || cachedWardMapWorld != mw)
            {
                wardCacheValid = true;
                cachedWardCount = count;
                cachedWardSig = sig;
                cachedWardWorldToCam = worldToCam;
                cachedWardProj = proj;
                cachedWardOverlaySize = overlaySize;
                cachedWardScreenW = sw;
                cachedWardScreenH = sh;
                cachedWardMapWorld = mw;

                cachedWardArcs.Clear();
                cachedWardPoints.Clear();
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.Kind != UnitKind.Ward || !u.IsAlive || u.Team != ownTeam) continue;
                    var wm = WardModifier.Of(u);
                    if (wm != null && wm.TrueSightRadius > 0f)
                        ProjectClippedCircleInto(cam, u.Position, wm.TrueSightRadius, 48,
                            SentryWardRingColor, 1.6f, cachedWardArcs, cachedWardPoints);
                }
            }

            int basePointOffset = projectedZonePoints.Count;
            for (int i = 0; i < cachedWardPoints.Count; i++)
                projectedZonePoints.Add(cachedWardPoints[i]);
            for (int i = 0; i < cachedWardArcs.Count; i++)
            {
                var arc = cachedWardArcs[i];
                arc.StartIndex += basePointOffset;
                projectedZoneArcs.Add(arc);
            }
        }

        ulong ComputeWorldOverlayHash()
        {
            const ulong fnvOffset = 14695981039346656037UL;
            const ulong fnvPrime = 1099511628211UL;
            static ulong Mix(ulong h, int v) => unchecked((h ^ (uint)v) * fnvPrime);
            static ulong MixPt(ulong h, Vector2 pt) => Mix(Mix(h, Mathf.RoundToInt(pt.x * 2f)), Mathf.RoundToInt(pt.y * 2f));
            static ulong MixCol(ulong h, Color col)
            {
                Color32 c = col;
                return Mix(h, c.r | (c.g << 8) | (c.b << 16) | (c.a << 24));
            }
            static ulong MixArcs(ulong h, List<ProjectedArc> arcs, List<Vector2> pts)
            {
                h = Mix(h, arcs.Count);
                for (int i = 0; i < arcs.Count; i++)
                {
                    var arc = arcs[i];
                    h = MixCol(Mix(Mix(h, arc.PointCount), Mathf.RoundToInt(arc.Width * 10f)), arc.Color);
                    for (int p = arc.StartIndex, end = p + arc.PointCount; p < end; p++)
                        h = MixPt(h, pts[p]);
                }
                return h;
            }
            static ulong MixPoly(ulong h, List<Vector2> pts, Color col)
            {
                h = Mix(h, pts.Count);
                if (pts.Count < 2) return h;
                h = MixCol(h, col);
                for (int i = 0; i < pts.Count; i++) h = MixPt(h, pts[i]);
                return h;
            }

            ulong hash = fnvOffset;
            hash = MixArcs(hash, projectedZoneArcs, projectedZonePoints);
            hash = Mix(hash, projectedChevrons.Count);
            for (int i = 0; i < projectedChevrons.Count; i++)
            {
                var c = projectedChevrons[i];
                hash = MixCol(MixPt(MixPt(MixPt(hash, c.Left), c.Tip), c.Right), c.Color);
            }
            hash = MixArcs(hash, projectedArcs, projectedArcPoints);
            hash = MixPoly(hash, projectedHoverPoints, hoverRingColor);
            hash = MixPoly(hash, projectedCirclePoints, rangeCircleColor);
            hash = MixPoly(hash, projectedCursorPoints, cursorRingColor);
            hash = Mix(hash, projectedRoutePoints.Count);
            for (int i = 0; i < projectedRoutePoints.Count; i++) hash = MixPt(hash, projectedRoutePoints[i]);
            hash = MixArcs(hash, projectedClickRings, projectedClickRingPoints);
            hash = Mix(hash, projectedClickArrows.Count);
            for (int i = 0; i < projectedClickArrows.Count; i++)
            {
                var c = projectedClickArrows[i];
                hash = Mix(MixCol(MixPt(MixPt(MixPt(hash, c.Left), c.Tip), c.Right), c.Color), Mathf.RoundToInt(c.Width * 10f));
            }
            hash = Mix(hash, projectedClickDots.Count);
            for (int i = 0; i < projectedClickDots.Count; i++)
            {
                var d = projectedClickDots[i];
                hash = MixCol(Mix(MixPt(hash, d.Center), Mathf.RoundToInt(d.Radius * 2f)), d.Color);
            }
            return hash;
        }

        void ProjectClippedCircle(Camera cam, System.Numerics.Vector2 origin, float radius, int segments, Color color, float width) =>
            ProjectClippedCircleInto(cam, origin, radius, segments, color, width, projectedZoneArcs, projectedZonePoints);

        void ProjectClippedCircleInto(Camera cam, System.Numerics.Vector2 origin, float radius, int segments, Color color, float width,
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints)
        {
            if (radius <= 0f || segments < 8) return;
            float step = Mathf.PI * 2f / segments;
            int arcStart = -1;
            int arcCount = 0;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                {
                    if (arcStart < 0) arcStart = targetPoints.Count;
                    targetPoints.Add(pt);
                    arcCount++;
                }
                else
                {
                    if (arcCount >= 2)
                        targetArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                    arcStart = -1;
                    arcCount = 0;
                }
            }
            if (arcCount >= 2)
                targetArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
        }

        void ProjectClippedEllipse(Camera cam, System.Numerics.Vector2 origin, System.Numerics.Vector2 forward,
            float sideRadius, float forwardRadius, int segments, Color color, float width)
        {
            if (sideRadius <= 0f || forwardRadius <= 0f || segments < 8) return;
            var dir = forward.LengthSquared() > 1e-6f ? System.Numerics.Vector2.Normalize(forward) : System.Numerics.Vector2.UnitX;
            var right = new System.Numerics.Vector2(-dir.Y, dir.X);
            float step = Mathf.PI * 2f / segments;
            int arcStart = -1, arcCount = 0;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * step;
                var simPt = origin + dir * (Mathf.Cos(a) * forwardRadius) + right * (Mathf.Sin(a) * sideRadius);
                if (TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                {
                    if (arcStart < 0) arcStart = projectedZonePoints.Count;
                    projectedZonePoints.Add(pt); arcCount++;
                }
                else
                {
                    if (arcCount >= 2) projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                    arcStart = -1; arcCount = 0;
                }
            }
            if (arcCount >= 2) projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
        }

        void ProjectClippedDashedCircleInto(Camera cam, System.Numerics.Vector2 origin, float radius, int dashes, Color color, float width,
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints)
        {
            if (radius <= 0f || dashes < 4) return;
            float pitch = Mathf.PI * 2f / dashes, dashSpan = pitch * 0.56f;
            for (int d = 0; d < dashes; d++)
            {
                float a0 = d * pitch;
                int arcStart = -1, arcCount = 0;
                for (int s = 0; s <= 2; s++)
                {
                    float a = a0 + dashSpan * (s * 0.5f);
                    var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    if (TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                    {
                        if (arcStart < 0) arcStart = targetPoints.Count;
                        targetPoints.Add(pt); arcCount++;
                    }
                    else
                    {
                        if (arcCount >= 2) targetArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                        arcStart = -1; arcCount = 0;
                    }
                }
                if (arcCount >= 2) targetArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
            }
        }

        void ProjectClippedSegment(Camera cam, System.Numerics.Vector2 from, System.Numerics.Vector2 to, int steps, Color color, float width)
        {
            steps = Mathf.Max(2, steps);
            int arcStart = -1;
            int arcCount = 0;
            for (int i = 0; i <= steps; i++)
            {
                var simPt = System.Numerics.Vector2.Lerp(from, to, i / (float)steps);
                if (TryProjectPoint(cam, WorldScale.ToWorld(simPt) + Vector3.up * 0.03f, out var pt))
                {
                    if (arcStart < 0) arcStart = projectedZonePoints.Count;
                    projectedZonePoints.Add(pt);
                    arcCount++;
                }
                else
                {
                    if (arcCount >= 2)
                        projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
                    arcStart = -1;
                    arcCount = 0;
                }
            }
            if (arcCount >= 2)
                projectedZoneArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = color, Width = width });
        }

        void ProjectCombatHitboxes(Camera cam, Simulation world, Simulation remote, Unit own)
        {
            static bool IsOwnSource(Simulation sim, int sourceId, Unit ownUnit)
            {
                if (ownUnit == null) return true;
                var src = sim.GetUnit(sourceId);
                return src != null && (src.Id == ownUnit.Id || sim.GetHero(src)?.Id == ownUnit.Id);
            }

            var allyHullColor = new Color(0.20f, 0.94f, 1.00f, 0.90f);
            var enemyHullColor = new Color(1.00f, 0.22f, 0.52f, 0.90f);
            var dashRingColor = new Color(1.00f, 0.72f, 0.16f, 0.94f);
            var dashLineColor = new Color(1.00f, 0.80f, 0.24f, 0.86f);
            var projRingColor = new Color(1.00f, 0.34f, 0.88f, 0.94f);
            var projVelColor = new Color(1.00f, 0.90f, 0.28f, 0.94f);

            int ownTeam = own?.Team ?? 0;
            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                if (predicted == null) continue;
                bool isOwn = own != null && (predicted.Id == own.Id || world.GetHero(predicted)?.Id == own.Id);
                var drawnSim = isOwn ? world : (remote ?? world);
                var unit = isOwn ? predicted : (remote?.GetUnit(predicted.Id) ?? predicted);
                if (unit == null || !unit.IsAlive) continue;

                bool sameTeam = unit.Team == ownTeam;
                if (!net.CanPreview && !sameTeam && own != null && !drawnSim.IsVisibleTo(unit, own))
                    continue;

                if (unit.IsTargetable || unit.Kind == UnitKind.Ward)
                    ProjectClippedCircle(cam, unit.Position, 24f, 24, sameTeam ? allyHullColor : enemyHullColor, 2.0f);

                if (unit.Dash is DashState dash)
                {
                    if (dash.Params.ForwardRadius >= 0f)
                    {
                        var dashDir = dash.Destination - unit.Position;
                        if (dashDir.LengthSquared() <= 1e-6f) dashDir = unit.Facing;
                        ProjectClippedEllipse(cam, unit.Position, dashDir, Mathf.Max(8f, dash.Params.HitRadius), Mathf.Max(8f, dash.Params.ForwardRadius), 32, dashRingColor, 2.2f);
                    }
                    else
                    {
                        ProjectClippedCircle(cam, unit.Position, Mathf.Max(24f, dash.Params.HitRadius), 32, dashRingColor, 2.2f);
                    }
                    ProjectClippedSegment(cam, unit.Position, dash.Destination, 8, dashLineColor, 2.0f);
                }
            }

            bool IsProjectileVisible(Simulation sim, Projectile p)
            {
                if (net.CanPreview || own == null) return true;
                var src = sim.GetUnit(p.SourceId);
                return (src != null && src.Team == ownTeam) || sim.HasSightFor(own, p.Position);
            }

            void DrawProjectileHitbox(Projectile p)
            {
                if (p.Params.ForwardRadius >= 0f)
                    ProjectClippedEllipse(cam, p.Position, p.Direction, Mathf.Max(8f, p.Params.Radius), Mathf.Max(8f, p.Params.ForwardRadius), 24, projRingColor, 2.0f);
                else
                    ProjectClippedCircle(cam, p.Position, Mathf.Max(16f, p.Params.Radius), 24, projRingColor, 2.0f);
                ProjectClippedSegment(cam, p.Position, p.Position + p.Direction * 90f, 4, projVelColor, 2.0f);
            }

            bool splitProjectiles = remote != null && remote != world && own != null;
            for (int i = 0; i < world.Projectiles.Count; i++)
            {
                var p = world.Projectiles[i];
                if (splitProjectiles && !IsOwnSource(world, p.SourceId, own)) continue;
                if (!IsProjectileVisible(world, p)) continue;
                DrawProjectileHitbox(p);
            }
            if (splitProjectiles)
            {
                for (int i = 0; i < remote.Projectiles.Count; i++)
                {
                    var p = remote.Projectiles[i];
                    if (IsOwnSource(remote, p.SourceId, own)) continue;
                    if (!IsProjectileVisible(remote, p)) continue;
                    DrawProjectileHitbox(p);
                }
            }
        }

        void ProjectCircle(Camera cam, System.Numerics.Vector2 origin, float radius, List<Vector2> dest)
        {
            float step = Mathf.PI * 2f / RangeCircleSegments;
            for (int i = 0; i <= RangeCircleSegments; i++)
            {
                float a = i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (!TryProjectPoint(cam, WorldScale.ToWorld(simPt), out var pt))
                {
                    dest.Clear();
                    return;
                }
                dest.Add(pt);
            }
        }

        void ProjectUnitGroundCues(Camera cam, Simulation world, Simulation remote, Unit own)
        {
            for (int i = 0; i < world.Units.Count; i++)
            {
                var predicted = world.Units[i];
                if (predicted == null) continue;
                bool isOwn = own != null && (predicted.Id == own.Id || world.GetHero(predicted)?.Id == own.Id);
                var remoteUnit = !isOwn && remote != null ? remote.GetUnit(predicted.Id) : null;
                var drawnSim = remoteUnit != null ? remote : world;
                var unit = remoteUnit ?? predicted;
                if (unit == null || !unit.IsTargetable || unit.IsProtected
                    || (unit.IsCamouflaged && (own == null || unit.Team == own.Team || drawnSim.IsCamouflagedFrom(unit, own)))) continue;
                if (!views.TryGetHudAnchor(unit.Id, out var groundPos, out _)) continue;

                var forward = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
                else forward.Normalize();
                var right = new Vector3(forward.z, 0f, -forward.x);
                static Vector3 GroundAt(Vector3 p) => new Vector3(p.x, WorldScale.GroundY(p.x, p.z) + 0.02f, p.z);

                if (TryProjectPoint(cam, GroundAt(groundPos + forward * 0.78f), out var tip)
                    && TryProjectPoint(cam, GroundAt(groundPos + forward * 0.56f - right * 0.22f), out var wingL)
                    && TryProjectPoint(cam, GroundAt(groundPos + forward * 0.56f + right * 0.22f), out var wingR))
                {
                    HudChrome.ResolveTeamRelation(unit, own, out bool isAlly, out bool isTeamColorMode);
                    Color chevronColor = isOwn ? new Color(0.38f, 0.95f, 0.52f, 0.92f)
                        : isTeamColorMode ? (unit.Team == 0 ? new Color(0.42f, 0.78f, 0.98f, 0.9f) : new Color(0.98f, 0.36f, 0.32f, 0.9f))
                        : isAlly ? (own == null ? new Color(0.38f, 0.95f, 0.52f, 0.92f) : new Color(0.42f, 0.78f, 0.98f, 0.9f))
                        : new Color(0.98f, 0.36f, 0.32f, 0.9f);
                    projectedChevrons.Add(new ProjectedChevron
                    {
                        Left = wingL,
                        Tip = tip,
                        Right = wingR,
                        Color = chevronColor,
                    });
                }

                for (int m = 0; m < unit.Modifiers.Count; m++)
                {
                    if (!(unit.Modifiers[m] is DefenseModifier def)) continue;
                    float arcDeg = Mathf.Clamp(def.Angle, 15f, 360f);
                    int segs = Mathf.Clamp(Mathf.CeilToInt(arcDeg / 360f * DefenseArcMaxSegments), 6, DefenseArcMaxSegments);
                    float centerRad = Mathf.Atan2(forward.z, forward.x);
                    float startRad = centerRad - (arcDeg * 0.5f) * Mathf.Deg2Rad;
                    float stepRad = (arcDeg * Mathf.Deg2Rad) / segs;

                    int startIdx = projectedArcPoints.Count;
                    bool valid = true;
                    for (int s = 0; s <= segs; s++)
                    {
                        float a = startRad + s * stepRad;
                        var ptWorld = GroundAt(groundPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.94f);
                        if (!TryProjectPoint(cam, ptWorld, out var ptLocal))
                        {
                            valid = false;
                            break;
                        }
                        projectedArcPoints.Add(ptLocal);
                    }

                    if (!valid)
                    {
                        projectedArcPoints.RemoveRange(startIdx, projectedArcPoints.Count - startIdx);
                        continue;
                    }

                    bool parry = def.Parry != ParryKind.None;
                    projectedArcs.Add(new ProjectedArc
                    {
                        StartIndex = startIdx,
                        PointCount = segs + 1,
                        Color = parry ? new Color(1f, 0.84f, 0.32f, 0.94f) : new Color(0.36f, 0.8f, 1f, 0.92f),
                        Width = 2.2f + Mathf.Clamp(def.Level, 1, 6) * 0.45f,
                    });
                }
            }
        }

        void DrawWorldOverlay(MeshGenerationContext context)
        {
            if (!hadProjectedOverlay) return;
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;

            DrawArcs(painter, projectedZoneArcs, projectedZonePoints);
            DrawChevrons(painter, projectedChevrons, 2.2f);
            DrawArcs(painter, projectedArcs, projectedArcPoints);

            DrawPolyline(painter, projectedHoverPoints, hoverRingColor, 2.2f);
            DrawPolyline(painter, projectedCirclePoints, rangeCircleColor, 1.8f);
            DrawPolyline(painter, projectedCursorPoints, cursorRingColor, 2.0f);
            DrawPolyline(painter, projectedRoutePoints, new Color(1f, 0.82f, 0.28f, 0.88f), 2.6f);

            DrawArcs(painter, projectedClickRings, projectedClickRingPoints);
            DrawChevrons(painter, projectedClickArrows, 2.2f);

            for (int i = 0; i < projectedClickDots.Count; i++)
            {
                var d = projectedClickDots[i];
                painter.fillColor = d.Color;
                painter.BeginPath();
                painter.Arc(d.Center, d.Radius, 0f, 360f);
                painter.ClosePath();
                painter.Fill();
            }
        }

        static void DrawArcs(Painter2D painter, List<ProjectedArc> arcs, List<Vector2> pts)
        {
            for (int i = 0; i < arcs.Count; i++)
            {
                var arc = arcs[i];
                if (arc.PointCount < 2) continue;
                painter.lineWidth = arc.Width;
                painter.strokeColor = arc.Color;
                painter.BeginPath();
                painter.MoveTo(pts[arc.StartIndex]);
                for (int p = 1; p < arc.PointCount; p++) painter.LineTo(pts[arc.StartIndex + p]);
                painter.Stroke();
            }
        }

        static void DrawChevrons(Painter2D painter, List<ProjectedChevron> list, float fallbackWidth)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                painter.lineWidth = c.Width > 0f ? c.Width : fallbackWidth;
                painter.strokeColor = c.Color;
                painter.BeginPath();
                painter.MoveTo(c.Left);
                painter.LineTo(c.Tip);
                painter.LineTo(c.Right);
                painter.Stroke();
            }
        }

        static void DrawPolyline(Painter2D painter, List<Vector2> pts, Color color, float width)
        {
            if (pts.Count < 2) return;
            painter.lineWidth = width;
            painter.lineJoin = LineJoin.Round;
            painter.strokeColor = color;
            painter.BeginPath();
            painter.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++)
                painter.LineTo(pts[i]);
            painter.Stroke();
        }

        void ProjectGroundClicks(Camera cam)
        {
            const float Diag = 0.70710678f;
            for (int i = 0; i < groundClicks.Count; i++)
            {
                var pulse = groundClicks[i];
                float p = Mathf.Clamp01(pulse.Age / Mathf.Max(0.01f, pulse.Duration));
                float easeOut = 1f - (1f - p) * (1f - p);
                float s = pulse.Scale;

                bool attack = pulse.Kind == GroundClickKind.AttackMove;
                var mainRgb = attack ? new Color(1.00f, 0.24f, 0.20f) : new Color(0.26f, 0.96f, 0.44f);
                var coreRgb = attack ? new Color(1.00f, 0.84f, 0.80f) : new Color(0.80f, 1.00f, 0.85f);

                // 1. Expanding terrain-hugging ripple ring.
                float ringRadius = Mathf.Lerp(10f, 54f, easeOut) * s;
                float ringAlpha = (1f - p) * (1f - p * 0.3f);
                int startIdx = projectedClickRingPoints.Count;
                float step = Mathf.PI * 2f / GroundClickRingSegments;
                bool validRing = true;
                for (int k = 0; k <= GroundClickRingSegments; k++)
                {
                    float a = k * step;
                    var simPt = pulse.SimPos + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ringRadius;
                    if (!TryProjectPoint(cam, WorldScale.ToWorld(simPt) + Vector3.up * 0.03f, out var local))
                    {
                        validRing = false;
                        break;
                    }
                    projectedClickRingPoints.Add(local);
                }
                if (validRing)
                {
                    int count = GroundClickRingSegments + 1;
                    projectedClickRings.Add(new ProjectedArc { StartIndex = startIdx, PointCount = count, Color = new Color(mainRgb.r, mainRgb.g, mainRgb.b, ringAlpha * 0.36f), Width = 4.6f });
                    projectedClickRings.Add(new ProjectedArc { StartIndex = startIdx, PointCount = count, Color = new Color(coreRgb.r, coreRgb.g, coreRgb.b, ringAlpha * 0.92f), Width = 1.9f });
                }
                else
                {
                    projectedClickRingPoints.RemoveRange(startIdx, projectedClickRingPoints.Count - startIdx);
                }

                // 2. Four 3D inward-and-downward converging MOBA click arrows.
                var groundCenter = WorldScale.ToWorld(pulse.SimPos) + Vector3.up * 0.03f;
                float arrowIn = Mathf.Clamp01(p / 0.12f);
                float arrowOut = 1f - Mathf.SmoothStep(0.55f, 1f, p);
                float arrowAlpha = arrowIn * arrowOut;
                if (arrowAlpha > 0.01f)
                {
                    float rTip = Mathf.Lerp(0.54f, 0.06f, easeOut) * s, hTip = Mathf.Lerp(0.30f, 0.03f, easeOut) * s;
                    float wingRadial = rTip + 0.18f * s, wingHeight = hTip + 0.14f * s, wingSide = 0.12f * s;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        float dx = (dir == 0 || dir == 3) ? Diag : -Diag;
                        float dz = (dir == 0 || dir == 1) ? Diag : -Diag;
                        var radial = new Vector3(dx, 0f, dz);
                        var tangent = new Vector3(-dz, 0f, dx);
                        var tipW = groundCenter + radial * rTip + Vector3.up * hTip;
                        var wingBase = groundCenter + radial * wingRadial + Vector3.up * wingHeight;
                        if (TryProjectPoint(cam, tipW, out var tip)
                            && TryProjectPoint(cam, wingBase - tangent * wingSide, out var left)
                            && TryProjectPoint(cam, wingBase + tangent * wingSide, out var right))
                        {
                            projectedClickArrows.Add(new ProjectedChevron { Left = left, Tip = tip, Right = right, Color = new Color(0.02f, 0.04f, 0.03f, arrowAlpha * 0.65f), Width = 4.4f });
                            projectedClickArrows.Add(new ProjectedChevron { Left = left, Tip = tip, Right = right, Color = new Color(mainRgb.r, mainRgb.g, mainRgb.b, arrowAlpha * 0.96f), Width = 2.2f });
                        }
                    }
                }

                // 3. Brief center impact dot flash.
                if (p < 0.45f && TryProjectPoint(cam, groundCenter, out var centerLocal))
                {
                    float dotT = 1f - p / 0.45f;
                    projectedClickDots.Add(new ProjectedClickDot { Center = centerLocal, Radius = Mathf.Lerp(1.6f, 4.4f, dotT) * s, Color = new Color(coreRgb.r, coreRgb.g, coreRgb.b, dotT * 0.95f) });
                }
            }
        }

        void UpdateRoundZoneBar(RoundState rounds, int ownTeam)
        {
            if (roundZoneBar == null) return;
            bool showZone = rounds.HasCaptureZone && !rounds.Duel.IsPreFight;
            HudChrome.SetDisplay(roundZoneBar, showZone);
            if (!showZone) return;

            bool zoneActive = rounds.IsCaptureZoneActive;
            int mode = zoneActive ? 2 : 1;
            if (mode != shownZoneMode)
            {
                shownZoneMode = mode;
                HudChrome.SetClass(roundZoneBar, "pending", !zoneActive);
                HudChrome.SetDisplay(zonePending, !zoneActive);
                var activeDisp = zoneActive ? DisplayStyle.Flex : DisplayStyle.None;
                HudChrome.SetDisplay(zoneAlly, activeDisp);
                HudChrome.SetDisplay(zoneDivider, activeDisp);
                HudChrome.SetDisplay(zoneEnemy, activeDisp);
                if (!zoneActive && shownZoneContested) { shownZoneContested = false; HudChrome.SetClass(roundZoneBar, "contested", false); }
            }
            if (!zoneActive)
            {
                int actSec = Mathf.CeilToInt(Mathf.Max(0f, rounds.ZoneActivationRemaining));
                if (actSec != shownZoneActSec) { shownZoneActSec = actSec; if (zonePending != null) zonePending.text = actSec > 0 ? $"ЗОНА ЧЕРЕЗ {actSec} с" : "ОЖИДАНИЕ ЗОНЫ"; }
                return;
            }
            int pctAlly = Mathf.Clamp(Mathf.FloorToInt(rounds.ZoneProgressOf(ownTeam) / RoundState.ZoneCaptureTime * 100f), 0, 100);
            int pctEnemy = Mathf.Clamp(Mathf.FloorToInt(rounds.ZoneProgressOf(1 - ownTeam) / RoundState.ZoneCaptureTime * 100f), 0, 100);
            if (pctAlly != shownZonePctAlly || pctEnemy != shownZonePctEnemy || ownTeam != shownZoneOwnTeam)
            {
                shownZonePctAlly = pctAlly; shownZonePctEnemy = pctEnemy; shownZoneOwnTeam = ownTeam;
                bool ownIsRed = ownTeam == 1;
                if (zoneAlly != null)
                {
                    zoneAlly.text = $"{(ownIsRed ? "Красные" : "Синие")}: {pctAlly}%";
                    HudChrome.SetClass(zoneAlly, "team-blue", !ownIsRed);
                    HudChrome.SetClass(zoneAlly, "team-red", ownIsRed);
                }
                if (zoneEnemy != null)
                {
                    zoneEnemy.text = $"{(ownIsRed ? "Синие" : "Красные")}: {pctEnemy}%";
                    HudChrome.SetClass(zoneEnemy, "team-blue", ownIsRed);
                    HudChrome.SetClass(zoneEnemy, "team-red", !ownIsRed);
                }
            }
            if (rounds.ZoneContested != shownZoneContested) { shownZoneContested = rounds.ZoneContested; HudChrome.SetClass(roundZoneBar, "contested", shownZoneContested); }
        }
    }
}
