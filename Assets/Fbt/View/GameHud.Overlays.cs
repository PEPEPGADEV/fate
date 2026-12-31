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
        internal static bool IsOverlayBlocked => activeHud != null && (activeHud.LobbyBlocking || activeHud.scoreboard?.IsOpen == true);
        Color flashStart, flashEnd;
        float flashElapsed, flashDuration, flashHoldDuration;
        Texture2D flashMask;
        Texture2D appliedFlashMask;
        int appliedFlashMaskMode = -1;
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
        float cachedCapStroke;
        Color32 cachedCapColor;
        static readonly Color RouteLineColor = new Color(1f, 0.82f, 0.28f, 0.88f);
        const ulong OverlayHashOffset = 14695981039346656037UL;
        const ulong OverlayHashPrime = 1099511628211UL;
        readonly HudMeshBuilder worldOverlayMesh = new HudMeshBuilder(1024, 3072);
        VisualElement hashedOverlayElement;
        VisualElement hashedStaticOverlayElement;
        ulong lastOverlayHash;
        ulong lastStaticOverlayHash;
        bool hadStaticOverlay;
        bool drawStaticZoneRings;

        void ResetWorldOverlayState()
        {
            hashedOverlayElement = null;
            hashedStaticOverlayElement = null;
            hadProjectedOverlay = false;
            lastOverlayHash = 0UL;
            hadStaticOverlay = false;
            lastStaticOverlayHash = 0UL;
            drawStaticZoneRings = false;
            staticZonesValid = false;
            appliedFlashMask = null;
            appliedFlashMaskMode = -1;
        }

        internal static void TriggerScreenFlash(Color startColor, Color endColor, float duration) =>
            TriggerScreenFlash(startColor, endColor, duration, maskResourcesPath: null, holdEndDuration: 0f);

        internal static void TriggerScreenFlash(Color startColor, Color endColor, float duration, string maskResourcesPath, float holdEndDuration = 0f)
        {
            if (activeHud == null || (duration <= 0f && holdEndDuration <= 0f)) return;
            Texture2D mask = HudAssets.LoadTexture(maskResourcesPath);
            activeHud.flashStart = startColor;
            activeHud.flashEnd = endColor;
            activeHud.flashElapsed = 0f;
            activeHud.flashDuration = Mathf.Max(0f, duration);
            activeHud.flashHoldDuration = Mathf.Max(0f, holdEndDuration);
            activeHud.flashMask = mask;
        }

        internal static void TriggerMemeFlash(string resourcesPath, float duration = 0.72f)
        {
            if (activeHud == null || activeHud.memeFlashOverlay == null || duration <= 0f || string.IsNullOrEmpty(resourcesPath)) return;
            var tex = HudAssets.LoadTexture(resourcesPath);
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
            activeHud.flashHoldDuration = 0f;
            activeHud.flashMask = null;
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
            float totalDur = flashDuration + flashHoldDuration;
            if (totalDur <= 0f)
            {
                HudChrome.SetDisplay(screenFlash, DisplayStyle.None);
                return;
            }
            if (!VfxPlayer.Paused) flashElapsed += Time.deltaTime;
            if (flashElapsed >= totalDur)
            {
                flashDuration = 0f;
                flashHoldDuration = 0f;
                flashMask = null;
                HudChrome.SetDisplay(screenFlash, DisplayStyle.None);
                return;
            }
            float t = flashDuration > 0f ? Mathf.Clamp01(flashElapsed / flashDuration) : 1f;
            Color c = Color.Lerp(flashStart, flashEnd, t);
            HudChrome.SetDisplay(screenFlash, DisplayStyle.Flex);
            if (flashMask != null)
            {
                if (appliedFlashMaskMode != 1 || appliedFlashMask != flashMask)
                {
                    appliedFlashMaskMode = 1;
                    appliedFlashMask = flashMask;
                    screenFlash.style.backgroundColor = Color.clear;
                    screenFlash.style.backgroundImage = new StyleBackground(flashMask);
                    screenFlash.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                }
                screenFlash.style.unityBackgroundImageTintColor = c;
            }
            else
            {
                if (appliedFlashMaskMode != 0)
                {
                    appliedFlashMaskMode = 0;
                    appliedFlashMask = null;
                    screenFlash.style.backgroundImage = StyleKeyword.None;
                    screenFlash.style.unityBackgroundImageTintColor = Color.white;
                }
                screenFlash.style.backgroundColor = c;
            }
        }

        bool TryProjectPoint(Camera cam, Vector3 worldPos, out Vector2 localPoint) =>
            HudChrome.TryWorldToLocal(worldOverlay, cam, worldPos, out localPoint);

        bool TryProjectPoint(VisualElement overlay, Camera cam, Vector3 worldPos, out Vector2 localPoint) =>
            HudChrome.TryWorldToLocal(overlay ?? worldOverlay, cam, worldPos, out localPoint);

        void ProjectWorldOverlays(Simulation world, Simulation remote, Unit own)
        {
            if (worldOverlay?.panel == null || worldStaticOverlay?.panel == null) return;
            if (hashedOverlayElement != worldOverlay || hashedStaticOverlayElement != worldStaticOverlay)
            {
                ResetWorldOverlayState();
                hashedOverlayElement = worldOverlay;
                hashedStaticOverlayElement = worldStaticOverlay;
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
            projectedRouteMarkers.Clear();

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

            bool prevDrawStaticZones = drawStaticZoneRings;
            bool showStaticZones = false;
            bool staticZonesRebuilt = false;

            if (cam != null && !LobbyBlocking && !shownCinematicHideHud)
            {
                if (world != null && world.Rounds.Enabled)
                    showStaticZones = RefreshCachedStaticZones(cam, world, own, out staticZonesRebuilt);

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

                if (elevatedRouteNodes.Count >= 1)
                    ProjectElevatedRoute(cam);

                if (hasRangeCircle && rangeOuterRadius > 0f)
                    ProjectClippedCircle(cam, rangeCircleOrigin, rangeOuterRadius, RangeCircleSegments, rangeOuterColor, 1.5f);
                if (hasRangeCircle && rangeCircleRadius > 0f)
                    ProjectCircle(cam, rangeCircleOrigin, rangeCircleRadius, projectedCirclePoints);
                if (hasCursorRing && cursorRingRadius > 0f)
                {
                    ProjectCircle(cam, cursorRingOrigin, cursorRingRadius, projectedCursorPoints);
                    if (cursorIllusions.Active && playerInput != null && Mouse.current != null)
                    {
                        var mousePos = Mouse.current.position.ReadValue();
                        for (int i = 0; i < CursorIllusions.Count; i++)
                        {
                            if (i == cursorIllusions.LiveIndex) continue;
                            if (!playerInput.ScreenPointOnGround(cursorIllusions.ScreenPoint(mousePos, i), out var center)) continue;
                            center = playerInput.ClampCursorRingPoint(world, center);
                            ProjectClippedCircle(cam, center, cursorRingRadius, RangeCircleSegments, cursorRingColor, 2f);
                            if (hasOuterCursorRing)
                                ProjectClippedDashedCircleInto(cam, center, outerCursorRingRadius, 36, outerCursorRingColor,
                                    2f, projectedZoneArcs, projectedZonePoints);
                        }
                    }
                }
                ProjectExtraAimOverlays(cam);
                if (hasHoverRing && hoverRingRadius > 0f)
                    ProjectCircle(cam, hoverRingOrigin, hoverRingRadius, projectedHoverPoints);
                if (buildingHighlights.Count > 0)
                    ProjectBuildingHighlights(cam);
                if (groundClicks.Count > 0)
                    ProjectGroundClicks(cam);
            }

            drawStaticZoneRings = showStaticZones && cachedStaticZoneArcs.Count > 0;
            bool hasStaticOverlay = drawStaticZoneRings;
            if (hasStaticOverlay || hadStaticOverlay)
            {
                bool staticDirty = hasStaticOverlay != hadStaticOverlay
                    || drawStaticZoneRings != prevDrawStaticZones
                    || staticZonesRebuilt;
                if (staticDirty)
                {
                    ulong staticHash = hasStaticOverlay ? ComputeStaticWorldOverlayHash() : 0UL;
                    if (hasStaticOverlay != hadStaticOverlay || (hasStaticOverlay && staticHash != lastStaticOverlayHash))
                    {
                        hadStaticOverlay = hasStaticOverlay;
                        lastStaticOverlayHash = staticHash;
                        worldStaticOverlay.MarkDirtyRepaint();
                    }
                }
            }

            bool hasOverlay = projectedChevrons.Count > 0
                || projectedArcs.Count > 0
                || projectedZoneArcs.Count > 0
                || projectedClickRings.Count > 0
                || projectedClickArrows.Count > 0
                || projectedClickDots.Count > 0
                || projectedRouteMarkers.Count > 0
                || projectedRoutePoints.Count >= 2
                || projectedCirclePoints.Count >= 3
                || projectedCursorPoints.Count >= 3
                || projectedHoverPoints.Count >= 3;
            if (!hasOverlay && !hadProjectedOverlay) return;
            ulong overlayHash = hasOverlay ? ComputeDynamicWorldOverlayHash() : 0UL;
            if (hasOverlay != hadProjectedOverlay || (hasOverlay && overlayHash != lastOverlayHash))
            {
                hadProjectedOverlay = hasOverlay;
                lastOverlayHash = overlayHash;
                worldOverlay.MarkDirtyRepaint();
            }
        }

        bool RefreshCachedStaticZones(Camera cam, Simulation world, Unit own, out bool rebuilt)
        {
            rebuilt = false;
            bool hasCap = world.Rounds.HasCaptureZone;
            if (!hasCap) return false;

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
            bool graceBurning = capActive && world.Rounds.IsOvertimeGraceBurning;
            float capStroke = !capActive ? 1.9f : graceBurning ? 3.2f : 2.4f;
            if (graceBurning)
            {
                float urgency = 1f - world.Rounds.OvertimeGraceFraction;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(9f, 18f, urgency));
                zoneColor = Color.Lerp(
                    new Color(1f, 0.58f, 0.24f, 0.78f),
                    new Color(1f, 0.26f, 0.20f, 0.94f),
                    Mathf.Clamp01(0.25f + 0.75f * pulse));
            }
            Color32 capColor32 = zoneColor;

            var worldToCam = cam.worldToCameraMatrix;
            var proj = cam.projectionMatrix;
            var overlaySize = worldStaticOverlay.contentRect.size;
            int sw = Screen.width, sh = Screen.height;
            var mw = MapWorld.Current;

            if (!staticZonesValid
                || cachedWorldToCam != worldToCam || cachedProj != proj
                || cachedOverlaySize != overlaySize || cachedScreenW != sw || cachedScreenH != sh
                || cachedMapWorld != mw || !cachedHasCap || cachedCapActive != capActive
                || cachedCapCenter != capCenter || cachedCapRadius != capRadius
                || cachedCapStroke != capStroke
                || cachedCapColor.r != capColor32.r || cachedCapColor.g != capColor32.g
                || cachedCapColor.b != capColor32.b || cachedCapColor.a != capColor32.a)
            {
                staticZonesValid = true;
                rebuilt = true;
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
                cachedCapStroke = capStroke;
                cachedCapColor = capColor32;

                cachedStaticZoneArcs.Clear();
                cachedStaticZonePoints.Clear();
                if (capActive)
                    ProjectClippedCircleInto(cam, capCenter, capRadius, 64, zoneColor, capStroke, cachedStaticZoneArcs, cachedStaticZonePoints, worldStaticOverlay);
                else
                    ProjectClippedDashedCircleInto(cam, capCenter, capRadius, 32, zoneColor, capStroke, cachedStaticZoneArcs, cachedStaticZonePoints, worldStaticOverlay);
            }

            return true;
        }

        static ulong MixOverlayHash(ulong h, int v) => unchecked((h ^ (uint)v) * OverlayHashPrime);

        static ulong MixOverlayPoint(ulong h, Vector2 pt) =>
            MixOverlayHash(MixOverlayHash(h, Mathf.RoundToInt(pt.x * 2f)), Mathf.RoundToInt(pt.y * 2f));

        static ulong MixOverlayColor(ulong h, Color col)
        {
            Color32 c = col;
            return MixOverlayHash(h, c.r | (c.g << 8) | (c.b << 16) | (c.a << 24));
        }

        static ulong MixOverlayArcs(ulong h, List<ProjectedArc> arcs, List<Vector2> pts)
        {
            h = MixOverlayHash(h, arcs.Count);
            for (int i = 0; i < arcs.Count; i++)
            {
                var arc = arcs[i];
                h = MixOverlayColor(MixOverlayHash(MixOverlayHash(h, arc.PointCount), Mathf.RoundToInt(arc.Width * 10f)), arc.Color);
                for (int p = arc.StartIndex, end = p + arc.PointCount; p < end; p++)
                    h = MixOverlayPoint(h, pts[p]);
            }
            return h;
        }

        static ulong MixOverlayPoly(ulong h, List<Vector2> pts, Color col)
        {
            h = MixOverlayHash(h, pts.Count);
            if (pts.Count < 2) return h;
            h = MixOverlayColor(h, col);
            for (int i = 0; i < pts.Count; i++) h = MixOverlayPoint(h, pts[i]);
            return h;
        }

        ulong ComputeStaticWorldOverlayHash()
        {
            ulong hash = OverlayHashOffset;
            hash = MixOverlayHash(hash, drawStaticZoneRings ? 1 : 0);
            if (drawStaticZoneRings)
                hash = MixOverlayArcs(hash, cachedStaticZoneArcs, cachedStaticZonePoints);
            return hash;
        }

        ulong ComputeDynamicWorldOverlayHash()
        {
            ulong hash = OverlayHashOffset;
            hash = MixOverlayArcs(hash, projectedZoneArcs, projectedZonePoints);
            hash = MixOverlayHash(hash, projectedChevrons.Count);
            for (int i = 0; i < projectedChevrons.Count; i++)
            {
                var c = projectedChevrons[i];
                hash = MixOverlayColor(MixOverlayPoint(MixOverlayPoint(MixOverlayPoint(hash, c.Left), c.Tip), c.Right), c.Color);
            }
            hash = MixOverlayArcs(hash, projectedArcs, projectedArcPoints);
            hash = MixOverlayPoly(hash, projectedHoverPoints, hoverRingColor);
            hash = MixOverlayPoly(hash, projectedCirclePoints, rangeCircleColor);
            hash = MixOverlayPoly(hash, projectedCursorPoints, cursorRingColor);
            hash = MixOverlayHash(hash, projectedRoutePoints.Count);
            for (int i = 0; i < projectedRoutePoints.Count; i++) hash = MixOverlayPoint(hash, projectedRoutePoints[i]);
            hash = MixOverlayArcs(hash, projectedClickRings, projectedClickRingPoints);
            hash = MixOverlayHash(hash, projectedClickArrows.Count);
            for (int i = 0; i < projectedClickArrows.Count; i++)
            {
                var c = projectedClickArrows[i];
                hash = MixOverlayHash(MixOverlayColor(MixOverlayPoint(MixOverlayPoint(MixOverlayPoint(hash, c.Left), c.Tip), c.Right), c.Color), Mathf.RoundToInt(c.Width * 10f));
            }
            hash = MixOverlayHash(hash, projectedRouteMarkers.Count);
            for (int i = 0; i < projectedRouteMarkers.Count; i++)
            {
                var m = projectedRouteMarkers[i];
                hash = MixOverlayColor(
                    MixOverlayColor(
                        MixOverlayHash(
                            MixOverlayHash(
                                MixOverlayHash(
                                    MixOverlayHash(MixOverlayPoint(hash, m.Center), Mathf.RoundToInt(m.Radius * 2f)),
                                    Mathf.RoundToInt(m.Width * 10f)),
                                (m.IsDiamond ? 1 : 0) | (m.IsActiveOrigin ? 2 : 0) | (m.IsPreview ? 4 : 0)),
                            m.StepNumber),
                        m.Color),
                    m.CoreColor);
            }
            hash = MixOverlayHash(hash, projectedClickDots.Count);
            for (int i = 0; i < projectedClickDots.Count; i++)
            {
                var d = projectedClickDots[i];
                hash = MixOverlayColor(MixOverlayHash(MixOverlayPoint(hash, d.Center), Mathf.RoundToInt(d.Radius * 2f)), d.Color);
            }
            return hash;
        }

        void ProjectClippedCircle(Camera cam, System.Numerics.Vector2 origin, float radius, int segments, Color color, float width) =>
            ProjectClippedCircleInto(cam, origin, radius, segments, color, width, projectedZoneArcs, projectedZonePoints);

        void ProjectClippedCircleInto(Camera cam, System.Numerics.Vector2 origin, float radius, int segments, Color color, float width,
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints, VisualElement targetOverlay = null)
        {
            if (radius <= 0f || segments < 8) return;
            float step = Mathf.PI * 2f / segments;
            int arcStart = -1;
            int arcCount = 0;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * step;
                var simPt = origin + new System.Numerics.Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (TryProjectPoint(targetOverlay, cam, WorldScale.ToWorld(simPt), out var pt))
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
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints, VisualElement targetOverlay = null)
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
                    if (TryProjectPoint(targetOverlay, cam, WorldScale.ToWorld(simPt), out var pt))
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

                bool sameTeam = own != null ? drawnSim.AreAllies(unit, own) : unit.Team == ownTeam;
                if (!net.CanPreview && !sameTeam && own != null && !drawnSim.IsVisibleTo(unit, own))
                    continue;

                if (unit.IsTargetable || unit.Kind == UnitKind.Ward)
                    ProjectClippedCircle(cam, unit.Position, unit.HullRadius, 24, sameTeam ? allyHullColor : enemyHullColor, 2.0f);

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
                return (src != null && sim.AreAllies(src, own)) || sim.HasSightFor(own, p.Position);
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

        void ProjectWorldLine(Camera cam, Vector3 camPos, Vector3 camFwd, Vector3 worldA, Vector3 worldB,
            Color color, float width, List<ProjectedArc> targetArcs, List<Vector2> targetPoints)
        {
            if (color.a <= 0.004f || width <= 0.05f) return;
            if (!TryProjectNearClippedSegment(cam, camPos, camFwd, worldA, worldB, out var ptA, out var ptB))
                return;
            int startIdx = targetPoints.Count;
            targetPoints.Add(ptA);
            targetPoints.Add(ptB);
            targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 2, Color = color, Width = width });
        }

        void ProjectClosedWorldQuad(Camera cam, Vector3 camPos, Vector3 camFwd,
            Vector3 w0, Vector3 w1, Vector3 w2, Vector3 w3,
            Color primaryColor, float primaryWidth,
            Color glowColor, float glowWidth,
            Color innerColor, float innerWidth,
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints)
        {
            bool allInFront = Vector3.Dot(w0 - camPos, camFwd) >= NearClipMinCamZ
                && Vector3.Dot(w1 - camPos, camFwd) >= NearClipMinCamZ
                && Vector3.Dot(w2 - camPos, camFwd) >= NearClipMinCamZ
                && Vector3.Dot(w3 - camPos, camFwd) >= NearClipMinCamZ;

            if (allInFront
                && TryProjectPoint(cam, w0, out var p0)
                && TryProjectPoint(cam, w1, out var p1)
                && TryProjectPoint(cam, w2, out var p2)
                && TryProjectPoint(cam, w3, out var p3))
            {
                int startIdx = targetPoints.Count;
                targetPoints.Add(p0);
                targetPoints.Add(p1);
                targetPoints.Add(p2);
                targetPoints.Add(p3);
                targetPoints.Add(p0); // 5th point closes loop and miter-joins all 4 corners cleanly
                if (glowColor.a > 0.004f && glowWidth > 0.05f)
                    targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 5, Color = glowColor, Width = glowWidth });
                if (primaryColor.a > 0.004f && primaryWidth > 0.05f)
                    targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 5, Color = primaryColor, Width = primaryWidth });
                if (innerColor.a > 0.004f && innerWidth > 0.05f)
                    targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 5, Color = innerColor, Width = innerWidth });
                return;
            }

            // Near-plane clipped fallback: draw every visible edge independently so partial frames never vanish.
            ProjectWorldQuadEdge(cam, camPos, camFwd, w0, w1, primaryColor, primaryWidth, glowColor, glowWidth, innerColor, innerWidth, targetArcs, targetPoints);
            ProjectWorldQuadEdge(cam, camPos, camFwd, w1, w2, primaryColor, primaryWidth, glowColor, glowWidth, innerColor, innerWidth, targetArcs, targetPoints);
            ProjectWorldQuadEdge(cam, camPos, camFwd, w2, w3, primaryColor, primaryWidth, glowColor, glowWidth, innerColor, innerWidth, targetArcs, targetPoints);
            ProjectWorldQuadEdge(cam, camPos, camFwd, w3, w0, primaryColor, primaryWidth, glowColor, glowWidth, innerColor, innerWidth, targetArcs, targetPoints);
        }

        void ProjectWorldQuadEdge(Camera cam, Vector3 camPos, Vector3 camFwd, Vector3 a, Vector3 b,
            Color primaryColor, float primaryWidth, Color glowColor, float glowWidth, Color innerColor, float innerWidth,
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints)
        {
            if (!TryProjectNearClippedSegment(cam, camPos, camFwd, a, b, out var pA, out var pB))
                return;
            int startIdx = targetPoints.Count;
            targetPoints.Add(pA);
            targetPoints.Add(pB);
            if (glowColor.a > 0.004f && glowWidth > 0.05f)
                targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 2, Color = glowColor, Width = glowWidth });
            if (primaryColor.a > 0.004f && primaryWidth > 0.05f)
                targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 2, Color = primaryColor, Width = primaryWidth });
            if (innerColor.a > 0.004f && innerWidth > 0.05f)
                targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = 2, Color = innerColor, Width = innerWidth });
        }

        void ProjectWorldHorizontalRing(Camera cam, Vector3 centerWorld, float radiusMeters, int segments,
            Color primaryColor, float primaryWidth, Color glowColor, float glowWidth,
            List<ProjectedArc> targetArcs, List<Vector2> targetPoints)
        {
            if (radiusMeters <= 0.02f || segments < 6) return;
            float step = Mathf.PI * 2f / segments;
            int startIdx = targetPoints.Count;
            bool allOk = true;
            for (int k = 0; k <= segments; k++)
            {
                float a = k == segments ? 0f : k * step;
                var wp = centerWorld + new Vector3(Mathf.Cos(a) * radiusMeters, 0f, Mathf.Sin(a) * radiusMeters);
                if (!TryProjectPoint(cam, wp, out var pt))
                {
                    allOk = false;
                    break;
                }
                targetPoints.Add(pt);
            }
            if (!allOk)
            {
                targetPoints.RemoveRange(startIdx, targetPoints.Count - startIdx);
                return;
            }
            int ptCount = segments + 1;
            if (glowColor.a > 0.004f && glowWidth > 0.05f)
                targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = ptCount, Color = glowColor, Width = glowWidth });
            if (primaryColor.a > 0.004f && primaryWidth > 0.05f)
                targetArcs.Add(new ProjectedArc { StartIndex = startIdx, PointCount = ptCount, Color = primaryColor, Width = primaryWidth });
        }

        void ProjectWorldWallBracket(Camera cam, Vector3 camPos, Vector3 camFwd,
            Vector3 wallCenterWorld, Vector3 outwardNormal, Color color, float scale, bool drawOutwardArrow)
        {
            var n = new Vector3(outwardNormal.x, 0f, outwardNormal.z);
            float nSq = n.sqrMagnitude;
            if (nSq < 1e-5f) n = Vector3.forward;
            else n /= Mathf.Sqrt(nSq);
            var tangent = new Vector3(-n.z, 0f, n.x);

            var faceCenter = wallCenterWorld + n * 0.05f;
            float halfW = 0.42f * scale;
            float halfH = 0.46f * scale;
            float armW = 0.16f * scale;
            float armH = 0.17f * scale;
            var bright = Color.Lerp(color, Color.white, 0.36f);
            bright.a = Mathf.Clamp01(color.a * 0.98f);
            var glow = new Color(color.r, color.g, color.b, color.a * 0.30f);

            // Four flush L-shaped architectural corner brackets on the exterior facade plane.
            for (int c = 0; c < 4; c++)
            {
                float sx = (c == 0 || c == 3) ? -1f : 1f;
                float sy = (c == 0 || c == 1) ? 1f : -1f;
                var corner = faceCenter + tangent * (sx * halfW) + Vector3.up * (sy * halfH);
                var legH = corner - tangent * (sx * armW);
                var legV = corner - Vector3.up * (sy * armH);
                if (TryProjectPoint(cam, legH, out var pH)
                    && TryProjectPoint(cam, corner, out var pC)
                    && TryProjectPoint(cam, legV, out var pV))
                {
                    projectedClickArrows.Add(new ProjectedChevron { Left = pH, Tip = pC, Right = pV, Color = glow, Width = 4.4f * scale });
                    projectedClickArrows.Add(new ProjectedChevron { Left = pH, Tip = pC, Right = pV, Color = bright, Width = 2.1f * scale });
                }
            }

            // Inner flush diamond in the wall plane.
            float dW = 0.20f * scale;
            float dH = 0.22f * scale;
            ProjectClosedWorldQuad(cam, camPos, camFwd,
                faceCenter + Vector3.up * dH,
                faceCenter + tangent * dW,
                faceCenter - Vector3.up * dH,
                faceCenter - tangent * dW,
                bright, 1.8f * scale,
                glow, 3.8f * scale,
                default, 0f,
                projectedArcs, projectedArcPoints);

            // Short outward kick-off normal indicator pointing away from the facade into the street.
            if (drawOutwardArrow)
            {
                var arrowStart = faceCenter + n * 0.04f;
                var arrowTip = faceCenter + n * (0.48f * scale);
                ProjectWorldLine(cam, camPos, camFwd, arrowStart, arrowTip, glow, 3.8f, projectedArcs, projectedArcPoints);
                ProjectWorldLine(cam, camPos, camFwd, arrowStart, arrowTip, bright, 1.8f, projectedArcs, projectedArcPoints);
                var wingBase = arrowTip - n * (0.14f * scale);
                if (TryProjectPoint(cam, arrowTip, out var pTip)
                    && TryProjectPoint(cam, wingBase + tangent * (0.11f * scale), out var pL)
                    && TryProjectPoint(cam, wingBase - tangent * (0.11f * scale), out var pR))
                {
                    projectedClickArrows.Add(new ProjectedChevron { Left = pL, Tip = pTip, Right = pR, Color = new Color(0.05f, 0.02f, 0.08f, 0.65f), Width = 3.8f });
                    projectedClickArrows.Add(new ProjectedChevron { Left = pL, Tip = pTip, Right = pR, Color = bright, Width = 2.0f });
                }
            }
        }

        void ProjectBuildingHighlights(Camera cam)
        {
            var camTr = cam.transform;
            Vector3 camPos = camTr.position;
            Vector3 camFwd = camTr.forward;
            float s = WorldScale.MetersPerUnit;

            for (int i = 0; i < buildingHighlights.Count; i++)
            {
                var bh = buildingHighlights[i];

                float navMinX = bh.Min.X * s;
                float navMaxX = bh.Max.X * s;
                float navMinZ = bh.Min.Y * s;
                float navMaxZ = bh.Max.Y * s;
                float navSizeX = Mathf.Max(0.5f, navMaxX - navMinX);
                float navSizeZ = Mathf.Max(0.5f, navMaxZ - navMinZ);

                // Prefer real 3D mesh WorldBounds XZ when tight to the building, guarding against wide merged occluders.
                bool useBoundsXZ = bh.HasWorldBounds
                    && bh.WorldBounds.size.x > 0.25f && bh.WorldBounds.size.z > 0.25f
                    && bh.WorldBounds.size.x <= navSizeX + 2.0f
                    && bh.WorldBounds.size.z <= navSizeZ + 2.0f;

                float wx0 = useBoundsXZ ? bh.WorldBounds.min.x : navMinX;
                float wx1 = useBoundsXZ ? bh.WorldBounds.max.x : navMaxX;
                float wz0 = useBoundsXZ ? bh.WorldBounds.min.z : navMinZ;
                float wz1 = useBoundsXZ ? bh.WorldBounds.max.z : navMaxZ;

                float gy0 = WorldScale.GroundY(wx0, wz0);
                float gy1 = WorldScale.GroundY(wx1, wz0);
                float gy2 = WorldScale.GroundY(wx1, wz1);
                float gy3 = WorldScale.GroundY(wx0, wz1);

                var g0 = new Vector3(wx0, gy0 + 0.08f, wz0); // SW
                var g1 = new Vector3(wx1, gy1 + 0.08f, wz0); // SE
                var g2 = new Vector3(wx1, gy2 + 0.08f, wz1); // NE
                var g3 = new Vector3(wx0, gy3 + 0.08f, wz1); // NW

                // Front-face-culled grounded street-curb highlight: ONLY camera-facing edges are drawn,
                // so HUD overlays never X-ray through solid building walls or float awkwardly across roofs.
                bool visSouth = camPos.z < wz0 + 0.25f;
                bool visEast = camPos.x > wx1 - 0.25f;
                bool visNorth = camPos.z > wz1 - 0.25f;
                bool visWest = camPos.x < wx0 + 0.25f;
                if (!visSouth && !visEast && !visNorth && !visWest)
                    visSouth = visEast = visWest = true;

                float casingAlpha = bh.IsHovered ? 0.70f : 0.34f;
                float casingW = bh.IsHovered ? bh.Width + 2.6f : bh.Width + 1.5f;
                var casingCol = new Color(0.04f, 0.02f, 0.06f, bh.Color.a * casingAlpha);
                var edgeMain = new Color(bh.Color.r, bh.Color.g, bh.Color.b, bh.Color.a * (bh.IsHovered ? 0.96f : 0.42f));
                var edgeInner = bh.IsHovered ? Color.Lerp(bh.Color, Color.white, 0.48f) : default;
                if (bh.IsHovered) edgeInner.a = bh.Color.a * 0.78f;

                // Building curbs draw into projectedZoneArcs so the elevated route always renders cleanly on top.
                if (visSouth) ProjectWorldQuadEdge(cam, camPos, camFwd, g0, g1, edgeMain, bh.Width, casingCol, casingW, edgeInner, bh.IsHovered ? 1.05f : 0f, projectedZoneArcs, projectedZonePoints);
                if (visEast) ProjectWorldQuadEdge(cam, camPos, camFwd, g1, g2, edgeMain, bh.Width, casingCol, casingW, edgeInner, bh.IsHovered ? 1.05f : 0f, projectedZoneArcs, projectedZonePoints);
                if (visNorth) ProjectWorldQuadEdge(cam, camPos, camFwd, g2, g3, edgeMain, bh.Width, casingCol, casingW, edgeInner, bh.IsHovered ? 1.05f : 0f, projectedZoneArcs, projectedZonePoints);
                if (visWest) ProjectWorldQuadEdge(cam, camPos, camFwd, g3, g0, edgeMain, bh.Width, casingCol, casingW, edgeInner, bh.IsHovered ? 1.05f : 0f, projectedZoneArcs, projectedZonePoints);

                // Subtle rising corner posts on camera-facing street corners only (never X-raying behind the facade).
                float postH = bh.IsHovered ? 1.15f : 0.46f;
                float postW = bh.IsHovered ? 2.0f : 1.35f;
                var postCol = new Color(bh.Color.r, bh.Color.g, bh.Color.b, bh.Color.a * (bh.IsHovered ? 0.86f : 0.40f));
                var postBack = new Color(0.04f, 0.02f, 0.06f, bh.Color.a * (bh.IsHovered ? 0.56f : 0.24f));
                if (visSouth || visWest) ProjectWorldQuadEdge(cam, camPos, camFwd, g0, g0 + Vector3.up * postH, postCol, postW, postBack, postW + 1.8f, default, 0f, projectedZoneArcs, projectedZonePoints);
                if (visSouth || visEast) ProjectWorldQuadEdge(cam, camPos, camFwd, g1, g1 + Vector3.up * postH, postCol, postW, postBack, postW + 1.8f, default, 0f, projectedZoneArcs, projectedZonePoints);
                if (visNorth || visEast) ProjectWorldQuadEdge(cam, camPos, camFwd, g2, g2 + Vector3.up * postH, postCol, postW, postBack, postW + 1.8f, default, 0f, projectedZoneArcs, projectedZonePoints);
                if (visNorth || visWest) ProjectWorldQuadEdge(cam, camPos, camFwd, g3, g3 + Vector3.up * postH, postCol, postW, postBack, postW + 1.8f, default, 0f, projectedZoneArcs, projectedZonePoints);

                // Hovered building exact landing pad (roof) or flush facade bracket (wall-cling, F climb/vault only).
                if (bh.ShowMarker)
                {
                    var mGroundBase = WorldScale.ToWorld(bh.MarkerPos);
                    var mWorld = mGroundBase + Vector3.up * (Mathf.Max(0f, bh.MarkerHeight) * s + 0.08f);

                    if (bh.MarkerIsWallCling)
                    {
                        var outward = new Vector3(bh.MarkerNormal.X, 0f, bh.MarkerNormal.Y);
                        if (outward.sqrMagnitude < 1e-4f)
                        {
                            var bCenter = new Vector3(0.5f * (wx0 + wx1), 0f, 0.5f * (wz0 + wz1));
                            outward = new Vector3(mWorld.x - bCenter.x, 0f, mWorld.z - bCenter.z);
                        }
                        ProjectWorldWallBracket(cam, camPos, camFwd, mWorld, outward, bh.Color, scale: 0.92f, drawOutwardArrow: false);
                    }
                    else
                    {
                        var padBack = new Color(0.04f, 0.02f, 0.06f, bh.Color.a * 0.72f);
                        var padBright = Color.Lerp(bh.Color, Color.white, 0.46f);
                        padBright.a = bh.Color.a * 0.96f;
                        ProjectWorldHorizontalRing(cam, mWorld, 0.50f, 20, bh.Color, 2.2f, padBack, 4.8f, projectedArcs, projectedArcPoints);
                        ProjectWorldHorizontalRing(cam, mWorld, 0.22f, 16, padBright, 1.5f, default, 0f, projectedArcs, projectedArcPoints);

                        const float tickIn = 0.28f;
                        const float tickOut = 0.62f;
                        ProjectWorldQuadEdge(cam, camPos, camFwd, mWorld + Vector3.right * tickIn, mWorld + Vector3.right * tickOut, padBright, 1.8f, padBack, 3.8f, default, 0f, projectedArcs, projectedArcPoints);
                        ProjectWorldQuadEdge(cam, camPos, camFwd, mWorld - Vector3.right * tickIn, mWorld - Vector3.right * tickOut, padBright, 1.8f, padBack, 3.8f, default, 0f, projectedArcs, projectedArcPoints);
                        ProjectWorldQuadEdge(cam, camPos, camFwd, mWorld + Vector3.forward * tickIn, mWorld + Vector3.forward * tickOut, padBright, 1.8f, padBack, 3.8f, default, 0f, projectedArcs, projectedArcPoints);
                        ProjectWorldQuadEdge(cam, camPos, camFwd, mWorld - Vector3.forward * tickIn, mWorld - Vector3.forward * tickOut, padBright, 1.8f, padBack, 3.8f, default, 0f, projectedArcs, projectedArcPoints);
                    }
                }
            }
        }

        static Vector3 EvaluateElevatedArcWorld(Vector4 fromNode, Vector4 toNode, float u,
            float lateralBowMeters = 0f, float verticalLiftMeters = 0f)
        {
            float sx = Mathf.Lerp(fromNode.x, toNode.x, u);
            float sy = Mathf.Lerp(fromNode.y, toNode.y, u);
            float h = Mathf.Lerp(fromNode.z, toNode.z, u);
            var wp = WorldScale.ToWorld(new System.Numerics.Vector2(sx, sy))
                + Vector3.up * (Mathf.Max(0f, h) * WorldScale.MetersPerUnit + 0.08f);
            float quad = 4f * u * (1f - u);
            if (Mathf.Abs(verticalLiftMeters) > 1e-3f)
                wp.y += quad * verticalLiftMeters;
            if (Mathf.Abs(lateralBowMeters) > 1e-3f)
            {
                float dx = toNode.x - fromNode.x;
                float dy = toNode.y - fromNode.y;
                float lenSq = dx * dx + dy * dy;
                if (lenSq > 1e-2f)
                {
                    float inv = 1f / Mathf.Sqrt(lenSq);
                    // Canonical sign-invariant horizontal normal so opposite A->B and B->A ping-pong legs bow cleanly apart.
                    var perp = new Vector3(-dy * inv, 0f, dx * inv);
                    if (perp.x < -1e-3f || (Mathf.Abs(perp.x) <= 1e-3f && perp.z < 0f))
                        perp = -perp;
                    wp += perp * (quad * lateralBowMeters);
                }
            }
            return wp;
        }

        static Color ElevatedBounceColor(int segmentIndex)
        {
            switch (segmentIndex)
            {
                case 0: return new Color(1.00f, 0.16f, 0.36f, 0.99f); // 1st bounce: sharp Nanaya crimson
                case 1: return new Color(0.98f, 0.12f, 0.48f, 0.99f); // 2nd bounce: vivid ruby-magenta
                case 2: return new Color(1.00f, 0.24f, 0.30f, 0.99f); // 3rd bounce: lethal scarlet
                default: return new Color(1.00f, 0.32f, 0.46f, 0.99f); // 4th bounce: incandescent crimson
            }
        }

        static bool SegmentsOverlapXZ(Vector4 a0, Vector4 a1, Vector4 b0, Vector4 b1)
        {
            const float threshSq = 280f * 280f;
            float dSame = (a0.x - b0.x) * (a0.x - b0.x) + (a0.y - b0.y) * (a0.y - b0.y);
            float dSame2 = (a1.x - b1.x) * (a1.x - b1.x) + (a1.y - b1.y) * (a1.y - b1.y);
            if (dSame <= threshSq && dSame2 <= threshSq) return true;
            float dRev = (a0.x - b1.x) * (a0.x - b1.x) + (a0.y - b1.y) * (a0.y - b1.y);
            float dRev2 = (a1.x - b0.x) * (a1.x - b0.x) + (a1.y - b0.y) * (a1.y - b0.y);
            return dRev <= threshSq && dRev2 <= threshSq;
        }

        void ProjectElevatedSegment(Camera cam, Vector3 camPos, Vector3 camFwd,
            Vector4 fromNode, Vector4 toNode,
            Color mainColor, bool isPreview, float lateralBowMeters = 0f, float verticalLiftMeters = 0f)
        {
            bool toWall = toNode.w > 0.5f;
            bool curved = Mathf.Abs(lateralBowMeters) > 1e-3f || Mathf.Abs(verticalLiftMeters) > 1e-3f;

            var casingCol = new Color(0.04f, 0.02f, 0.06f, isPreview ? 0.78f : 0.88f);
            var coreCol = new Color(mainColor.r, mainColor.g, mainColor.b, isPreview ? 0.96f : 1.00f);
            var innerCol = Color.Lerp(mainColor, Color.white, 0.42f);
            innerCol.a = isPreview ? 0.68f : 0.74f;

            var wStart = EvaluateElevatedArcWorld(fromNode, toNode, 0f, lateralBowMeters, verticalLiftMeters);
            var wEnd = EvaluateElevatedArcWorld(fromNode, toNode, 1f, lateralBowMeters, verticalLiftMeters);
            float screenSpan = (TryProjectPoint(cam, wStart, out var sA) && TryProjectPoint(cam, wEnd, out var sB))
                ? Vector2.Distance(sA, sB)
                : 140f;

            // Single razor-sharp 3D vector with dark obsidian casing (zero parallax double-line ground shadow).
            if (!isPreview)
            {
                if (!curved)
                {
                    ProjectWorldQuadEdge(cam, camPos, camFwd, wStart, wEnd,
                        coreCol, 3.8f, casingCol, 7.2f, innerCol, 1.05f,
                        projectedArcs, projectedArcPoints);
                }
                else
                {
                    const int arcSteps = 12;
                    int arcStart = projectedArcPoints.Count;
                    int arcCount = 0;
                    for (int k = 0; k <= arcSteps; k++)
                    {
                        var wp = EvaluateElevatedArcWorld(fromNode, toNode, k / (float)arcSteps, lateralBowMeters, verticalLiftMeters);
                        if (TryProjectPoint(cam, wp, out var lp))
                        {
                            projectedArcPoints.Add(lp);
                            arcCount++;
                        }
                        else
                        {
                            if (arcCount >= 2)
                            {
                                projectedArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = casingCol, Width = 7.2f });
                                projectedArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = coreCol, Width = 3.8f });
                                projectedArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = innerCol, Width = 1.05f });
                            }
                            arcStart = projectedArcPoints.Count;
                            arcCount = 0;
                        }
                    }
                    if (arcCount >= 2)
                    {
                        projectedArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = casingCol, Width = 7.2f });
                        projectedArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = coreCol, Width = 3.8f });
                        projectedArcs.Add(new ProjectedArc { StartIndex = arcStart, PointCount = arcCount, Color = innerCol, Width = 1.05f });
                    }
                }
            }
            else
            {
                int dashes = Mathf.Clamp(Mathf.RoundToInt(screenSpan / 22f), 4, 12);
                for (int d = 0; d < dashes; d++)
                {
                    float u0 = (d + 0.10f) / dashes;
                    float u1 = (d + 0.66f) / dashes;
                    var wA = EvaluateElevatedArcWorld(fromNode, toNode, u0, lateralBowMeters, verticalLiftMeters);
                    var wB = EvaluateElevatedArcWorld(fromNode, toNode, u1, lateralBowMeters, verticalLiftMeters);
                    ProjectWorldQuadEdge(cam, camPos, camFwd, wA, wB,
                        coreCol, 3.0f, casingCol, 6.0f, default, 0f,
                        projectedArcs, projectedArcPoints);
                }
            }

            // Sharp high-contrast directional flow chevron(s) along the trajectory.
            int chevronCount = screenSpan >= 175f ? 2 : 1;
            var chevronBack = new Color(0.04f, 0.02f, 0.06f, isPreview ? 0.72f : 0.86f);
            var chevronCore = toWall
                ? Color.Lerp(mainColor, Color.white, 0.64f)
                : new Color(1.00f, 0.92f, 0.56f, 0.99f);
            chevronCore.a = isPreview ? 0.94f : 0.99f;

            for (int c = 0; c < chevronCount; c++)
            {
                float u = chevronCount == 2 ? (c == 0 ? 0.36f : 0.68f) : 0.52f;
                var wPrev = EvaluateElevatedArcWorld(fromNode, toNode, Mathf.Max(0f, u - 0.05f), lateralBowMeters, verticalLiftMeters);
                var wCur = EvaluateElevatedArcWorld(fromNode, toNode, u, lateralBowMeters, verticalLiftMeters);
                if (!TryProjectPoint(cam, wPrev, out var pPrev) || !TryProjectPoint(cam, wCur, out var pCur))
                    continue;
                var dir2D = pCur - pPrev;
                float len = dir2D.magnitude;
                if (len < 1.5f) continue;
                dir2D /= len;
                var perp2D = new Vector2(-dir2D.y, dir2D.x);
                float tipLen = isPreview ? 5.4f : 6.4f;
                float backLen = isPreview ? 4.4f : 5.2f;
                float wingHalf = isPreview ? 4.8f : 5.6f;
                var tip = pCur + dir2D * tipLen;
                var left = pCur - dir2D * backLen + perp2D * wingHalf;
                var right = pCur - dir2D * backLen - perp2D * wingHalf;
                projectedClickArrows.Add(new ProjectedChevron { Left = left, Tip = tip, Right = right, Color = chevronBack, Width = isPreview ? 4.4f : 5.0f });
                projectedClickArrows.Add(new ProjectedChevron { Left = left, Tip = tip, Right = right, Color = chevronCore, Width = isPreview ? 2.1f : 2.4f });
            }
        }

        void ProjectElevatedRouteNode(Camera cam, Vector3 camPos, Vector3 camFwd,
            Vector4 node,
            int nodeIndex, bool isActiveOrigin, bool isPreview, Color nodeAccentColor, int markerBaseCount)
        {
            bool isOrigin = nodeIndex == 0;
            float s = WorldScale.MetersPerUnit;
            var simPos = new System.Numerics.Vector2(node.x, node.y);
            var groundBase = WorldScale.ToWorld(simPos);
            var groundPos = groundBase + Vector3.up * 0.08f;
            var nodeWorld = groundBase + Vector3.up * (Mathf.Max(0f, node.z) * s + 0.08f);

            bool isWall = node.w > 0.5f;
            var wallCol = nodeAccentColor.a > 0.01f ? nodeAccentColor : new Color(1.00f, 0.30f, 0.50f, 0.98f);
            var wallCore = new Color(1.00f, 0.96f, 0.98f, isPreview ? 0.92f : 0.99f);
            var goldCol = isPreview ? nodeAccentColor : new Color(1.00f, 0.74f, 0.16f, 0.99f);
            var goldCore = new Color(1.00f, 0.96f, 0.78f, isPreview ? 0.90f : 0.99f);

            // Origin dot anchoring node 0 cleanly to the perched (invisible) hero.
            if (isOrigin)
            {
                if (TryProjectPoint(cam, nodeWorld, out var originLocal))
                {
                    projectedRouteMarkers.Add(new ProjectedRouteMarker
                    {
                        Center = originLocal,
                        Radius = 4.4f,
                        Width = 2.0f,
                        Color = new Color(1.00f, 0.36f, 0.54f, 0.96f),
                        CoreColor = new Color(1.00f, 0.96f, 0.98f, 0.98f),
                        IsDiamond = false,
                        StepNumber = -1,
                        IsActiveOrigin = false,
                        IsPreview = false,
                    });
                }
                return;
            }

            // Ground landing finisher: crisp warm-gold street reticle (suppressed when an enemy strike-lock reticle already marks this exact spot).
            if (!isWall && !HasElevatedStrikeLockNear(simPos))
            {
                var gBack = new Color(0.04f, 0.02f, 0.06f, isPreview ? 0.76f : 0.86f);
                var gBright = Color.Lerp(goldCol, Color.white, 0.44f);
                gBright.a = isPreview ? 0.94f : 0.98f;
                ProjectWorldHorizontalRing(cam, groundPos, 0.60f, 20, goldCol, isPreview ? 2.4f : 2.7f, gBack, isPreview ? 5.2f : 5.8f, projectedArcs, projectedArcPoints);
                ProjectWorldHorizontalRing(cam, groundPos, 0.24f, 14, gBright, 1.5f, default, 0f, projectedArcs, projectedArcPoints);
                ProjectWorldQuadEdge(cam, camPos, camFwd, groundPos + Vector3.right * 0.32f, groundPos + Vector3.right * 0.74f, gBright, 1.9f, gBack, 4.2f, default, 0f, projectedArcs, projectedArcPoints);
                ProjectWorldQuadEdge(cam, camPos, camFwd, groundPos - Vector3.right * 0.32f, groundPos - Vector3.right * 0.74f, gBright, 1.9f, gBack, 4.2f, default, 0f, projectedArcs, projectedArcPoints);
                ProjectWorldQuadEdge(cam, camPos, camFwd, groundPos + Vector3.forward * 0.32f, groundPos + Vector3.forward * 0.74f, gBright, 1.9f, gBack, 4.2f, default, 0f, projectedArcs, projectedArcPoints);
                ProjectWorldQuadEdge(cam, camPos, camFwd, groundPos - Vector3.forward * 0.32f, groundPos - Vector3.forward * 0.74f, gBright, 1.9f, gBack, 4.2f, default, 0f, projectedArcs, projectedArcPoints);
            }

            if (TryProjectPoint(cam, nodeWorld, out var localPt))
            {
                int stepNum = (isWall && nodeIndex >= 1 && nodeIndex <= 4) ? nodeIndex : -1;
                if (stepNum > 0)
                {
                    int overlapCount = 0;
                    for (int prev = markerBaseCount; prev < projectedRouteMarkers.Count; prev++)
                    {
                        if (projectedRouteMarkers[prev].StepNumber > 0
                            && (projectedRouteMarkers[prev].Center - localPt).sqrMagnitude < 24f * 24f)
                        {
                            overlapCount++;
                        }
                    }
                    if (overlapCount > 0)
                        localPt += new Vector2(20f * overlapCount, -15f * overlapCount);
                }

                if (isWall)
                {
                    projectedRouteMarkers.Add(new ProjectedRouteMarker
                    {
                        Center = localPt,
                        Radius = stepNum > 0 ? (isPreview ? 8.6f : 9.4f) : 5.4f,
                        Width = isPreview ? 2.0f : 2.4f,
                        Color = wallCol,
                        CoreColor = wallCore,
                        IsDiamond = stepNum <= 0,
                        StepNumber = stepNum,
                        IsActiveOrigin = isActiveOrigin && !isPreview,
                        IsPreview = isPreview,
                    });
                }
                else
                {
                    projectedRouteMarkers.Add(new ProjectedRouteMarker
                    {
                        Center = localPt,
                        Radius = isPreview ? 4.4f : 5.2f,
                        Width = isPreview ? 1.8f : 2.1f,
                        Color = goldCol,
                        CoreColor = goldCore,
                        IsDiamond = false,
                        StepNumber = -1,
                        IsActiveOrigin = false,
                        IsPreview = isPreview,
                    });
                }
            }
        }

        bool HasElevatedStrikeLockNear(System.Numerics.Vector2 simPos)
        {
            const float threshSq = 120f * 120f;
            for (int i = 0; i < elevatedStrikeLocks.Count; i++)
            {
                if (System.Numerics.Vector2.DistanceSquared(elevatedStrikeLocks[i].SimPos, simPos) <= threshSq)
                    return true;
            }
            return false;
        }

        void ProjectElevatedStrikeLocks(Camera cam, Vector3 camPos, Vector3 camFwd)
        {
            const float Diag = 0.70710678f;
            for (int i = 0; i < elevatedStrikeLocks.Count; i++)
            {
                var lk = elevatedStrikeLocks[i];
                var center = WorldScale.ToWorld(lk.SimPos) + Vector3.up * 0.08f;
                var mainCol = lk.IsFinal
                    ? new Color(1.00f, 0.78f, 0.22f, lk.IsPreview ? 0.94f : 0.99f)
                    : new Color(1.00f, 0.28f, 0.38f, lk.IsPreview ? 0.90f : 0.98f);
                var innerCol = Color.Lerp(mainCol, Color.white, 0.45f);
                innerCol.a = mainCol.a;
                var backCol = new Color(0.04f, 0.02f, 0.06f, lk.IsPreview ? 0.72f : 0.84f);

                float outerR = lk.IsFinal ? 0.82f : 0.70f;
                ProjectWorldHorizontalRing(cam, center, outerR, 24, mainCol, 2.5f, backCol, 5.4f, projectedArcs, projectedArcPoints);
                if (lk.IsFinal)
                    ProjectWorldHorizontalRing(cam, center, 0.48f, 18, new Color(1.00f, 0.28f, 0.36f, mainCol.a), 2.0f, default, 0f, projectedArcs, projectedArcPoints);

                float tickIn = outerR - 0.14f;
                float tickOut = outerR + 0.28f;
                for (int d = 0; d < 4; d++)
                {
                    float dx = (d == 0 || d == 3) ? Diag : -Diag;
                    float dz = (d == 0 || d == 1) ? Diag : -Diag;
                    var dir = new Vector3(dx, 0f, dz);
                    ProjectWorldQuadEdge(cam, camPos, camFwd, center + dir * tickIn, center + dir * tickOut,
                        innerCol, 2.1f, backCol, 4.4f, default, 0f, projectedArcs, projectedArcPoints);
                }
            }
        }

        void ProjectElevatedRoute(Camera cam)
        {
            int count = elevatedRouteNodes.Count;
            if (count <= 0 || (count == 1 && !hasElevatedPreview)) return;

            var camTr = cam.transform;
            Vector3 camPos = camTr.position;
            Vector3 camFwd = camTr.forward;

            var landSegCol = new Color(1.00f, 0.74f, 0.16f, 0.99f);
            int totalSegs = (count - 1) + (hasElevatedPreview ? 1 : 0);

            var segFrom = elevatedSegFromScratch;
            var segTo = elevatedSegToScratch;
            int segCount = Mathf.Min(totalSegs, segFrom.Length);
            for (int i = 0; i < segCount; i++)
            {
                bool isPrev = hasElevatedPreview && i == count - 1;
                segFrom[i] = isPrev ? elevatedRouteNodes[count - 1] : elevatedRouteNodes[i];
                segTo[i] = isPrev ? elevatedPreviewTarget : elevatedRouteNodes[i + 1];
            }

            // Separate ONLY colliding ping-pong segments (A->B and B->A); non-overlapping routes stay laser-straight.
            for (int i = 0; i < segCount; i++)
            {
                bool isPrev = hasElevatedPreview && i == count - 1;
                bool toWall = segTo[i].w > 0.5f;
                var segCol = toWall
                    ? (isPrev ? Color.Lerp(ElevatedBounceColor(Mathf.Max(0, count - 1)), Color.white, 0.24f) : ElevatedBounceColor(i))
                    : (isPrev ? elevatedPreviewColor : landSegCol);

                float bow = 0f;
                float lift = 0f;
                if (toWall)
                {
                    int groupSize = 0;
                    int groupRank = 0;
                    for (int j = 0; j < segCount; j++)
                    {
                        if (segTo[j].w <= 0.5f) continue;
                        if (j == i || SegmentsOverlapXZ(segFrom[i], segTo[i], segFrom[j], segTo[j]))
                        {
                            if (j < i) groupRank++;
                            groupSize++;
                        }
                    }
                    if (groupSize >= 2)
                    {
                        float centered = groupRank - 0.5f * (groupSize - 1);
                        float segLenM = Mathf.Sqrt(
                            (segTo[i].x - segFrom[i].x) * (segTo[i].x - segFrom[i].x)
                            + (segTo[i].y - segFrom[i].y) * (segTo[i].y - segFrom[i].y)) * WorldScale.MetersPerUnit;
                        float bowStep = Mathf.Clamp(segLenM * 0.22f, 0.36f, 1.05f);
                        bow = centered * bowStep;
                        lift = (groupRank % 2 == 0) ? -0.14f : 0.24f;
                    }
                }

                ProjectElevatedSegment(cam, camPos, camFwd, segFrom[i], segTo[i], segCol, isPrev,
                    lateralBowMeters: bow, verticalLiftMeters: lift);
            }

            if (elevatedStrikeLocks.Count > 0)
                ProjectElevatedStrikeLocks(cam, camPos, camFwd);

            int markerBase = projectedRouteMarkers.Count;
            bool chainOpen = elevatedRouteNodes[count - 1].w > 0.5f;
            for (int i = 0; i < count; i++)
            {
                bool isActiveTail = chainOpen && i == count - 1 && count >= 2;
                var nodeCol = i >= 1 && elevatedRouteNodes[i].w > 0.5f ? ElevatedBounceColor(i - 1) : landSegCol;
                ProjectElevatedRouteNode(cam, camPos, camFwd, elevatedRouteNodes[i],
                    nodeIndex: i, isActiveOrigin: isActiveTail, isPreview: false, nodeAccentColor: nodeCol, markerBaseCount: markerBase);
            }

            if (hasElevatedPreview)
            {
                int nextIdx = Mathf.Max(0, count - 1);
                var previewCol = elevatedPreviewTarget.w > 0.5f
                    ? Color.Lerp(ElevatedBounceColor(nextIdx), Color.white, 0.26f)
                    : elevatedPreviewColor;
                ProjectElevatedRouteNode(cam, camPos, camFwd, elevatedPreviewTarget,
                    nodeIndex: count, isActiveOrigin: false, isPreview: true, nodeAccentColor: previewCol, markerBaseCount: markerBase);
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
                    || (unit.IsCamouflaged && (own == null || drawnSim.AreAllies(unit, own) || drawnSim.IsCamouflagedFrom(unit, own)))) continue;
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
                    bool disguisedHostile = !isOwn && own != null && UnitViews.TryGetLocalHostileDisguise(own, unit, out _);
                    Color chevronColor = isOwn ? new Color(0.38f, 0.95f, 0.52f, 0.92f)
                        : disguisedHostile ? new Color(0.98f, 0.36f, 0.32f, 0.9f)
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

        void DrawStaticWorldOverlay(MeshGenerationContext context)
        {
            if (!hadStaticOverlay) return;
            var mb = worldOverlayMesh;
            mb.Clear();

            if (drawStaticZoneRings)
                DrawArcs(mb, cachedStaticZoneArcs, cachedStaticZonePoints);

            mb.Flush(context);
        }

        void DrawWorldOverlay(MeshGenerationContext context)
        {
            if (!hadProjectedOverlay) return;
            var mb = worldOverlayMesh;
            mb.Clear();

            DrawArcs(mb, projectedZoneArcs, projectedZonePoints);
            DrawChevrons(mb, projectedChevrons, 2.2f);
            DrawArcs(mb, projectedArcs, projectedArcPoints);

            if (projectedHoverPoints.Count >= 2)
                mb.AddPolyline(projectedHoverPoints, 0, projectedHoverPoints.Count, 2.2f, hoverRingColor, closed: true);
            if (projectedCirclePoints.Count >= 2)
                mb.AddPolyline(projectedCirclePoints, 0, projectedCirclePoints.Count, 1.8f, rangeCircleColor, closed: true);
            if (projectedCursorPoints.Count >= 2)
                mb.AddPolyline(projectedCursorPoints, 0, projectedCursorPoints.Count, 2.0f, cursorRingColor, closed: true);
            if (projectedRoutePoints.Count >= 2)
                mb.AddPolyline(projectedRoutePoints, 0, projectedRoutePoints.Count, 2.6f, RouteLineColor, closed: false);

            DrawArcs(mb, projectedClickRings, projectedClickRingPoints);
            DrawChevrons(mb, projectedClickArrows, 2.2f);
            DrawRouteMarkers(mb);

            for (int i = 0; i < projectedClickDots.Count; i++)
            {
                var d = projectedClickDots[i];
                mb.AddDisc(d.Center, d.Radius, d.Color, segments: 12);
            }

            mb.Flush(context);
        }

        void DrawRouteMarkers(HudMeshBuilder mb)
        {
            for (int i = 0; i < projectedRouteMarkers.Count; i++)
            {
                var m = projectedRouteMarkers[i];
                var backing = new Color(0.04f, 0.02f, 0.07f, m.Color.a * (m.IsPreview ? 0.72f : 0.90f));
                if (m.IsActiveOrigin)
                {
                    // Clean outer halo marking the active tail node from which the next Q/W launches.
                    float pulseR = m.Radius + 4.2f;
                    mb.AddRing(m.Center, pulseR, 3.6f, new Color(0.04f, 0.02f, 0.07f, 0.72f), segments: 20);
                    mb.AddRing(m.Center, pulseR, 1.85f, new Color(1.00f, 0.92f, 0.96f, 0.96f), segments: 20);
                }

                if (m.StepNumber > 0)
                {
                    mb.AddDisc(m.Center, m.Radius + 1.4f, backing, segments: 20);
                    mb.AddRing(m.Center, m.Radius, m.Width, m.Color, segments: 20);
                    DrawRouteStepDigit(mb, m.Center, m.StepNumber, m.CoreColor);
                }
                else if (m.IsDiamond)
                {
                    float r = m.Radius;
                    diamondScratch[0] = new Vector2(m.Center.x, m.Center.y - r);
                    diamondScratch[1] = new Vector2(m.Center.x + r, m.Center.y);
                    diamondScratch[2] = new Vector2(m.Center.x, m.Center.y + r);
                    diamondScratch[3] = new Vector2(m.Center.x - r, m.Center.y);
                    mb.AddClosedPolygonOutline(diamondScratch, 4, m.Width + 2.2f, backing);
                    mb.AddClosedPolygonOutline(diamondScratch, 4, m.Width, m.Color);
                    mb.AddDiamond(m.Center, Mathf.Max(1.6f, r * 0.42f), m.CoreColor);
                }
                else
                {
                    mb.AddDisc(m.Center, m.Radius + 1.2f, backing, segments: 16);
                    mb.AddRing(m.Center, m.Radius, m.Width, m.Color, segments: 16);
                    mb.AddDisc(m.Center, Mathf.Max(1.6f, m.Radius * 0.42f), m.CoreColor, segments: 10);
                }
            }
        }

        static void DrawRouteStepDigit(HudMeshBuilder mb, Vector2 c, int digit, Color col)
        {
            const float w = 2.8f;
            const float h = 4.5f;
            const float stroke = 1.85f;
            switch (digit)
            {
                case 1:
                    mb.AddLine(new Vector2(c.x + 0.3f, c.y - h), new Vector2(c.x + 0.3f, c.y + h), stroke, col);
                    mb.AddLine(new Vector2(c.x - 1.6f, c.y - h + 1.9f), new Vector2(c.x + 0.5f, c.y - h), stroke, col);
                    mb.AddLine(new Vector2(c.x - 1.9f, c.y + h), new Vector2(c.x + 2.2f, c.y + h), stroke, col);
                    break;
                case 2:
                    mb.AddLine(new Vector2(c.x - w, c.y - h), new Vector2(c.x + w, c.y - h), stroke, col);
                    mb.AddLine(new Vector2(c.x + w, c.y - h), new Vector2(c.x + w, c.y), stroke, col);
                    mb.AddLine(new Vector2(c.x + w, c.y), new Vector2(c.x - w, c.y), stroke, col);
                    mb.AddLine(new Vector2(c.x - w, c.y), new Vector2(c.x - w, c.y + h), stroke, col);
                    mb.AddLine(new Vector2(c.x - w, c.y + h), new Vector2(c.x + w, c.y + h), stroke, col);
                    break;
                case 3:
                    mb.AddLine(new Vector2(c.x - w, c.y - h), new Vector2(c.x + w, c.y - h), stroke, col);
                    mb.AddLine(new Vector2(c.x + w, c.y - h), new Vector2(c.x + w, c.y + h), stroke, col);
                    mb.AddLine(new Vector2(c.x - w + 0.5f, c.y), new Vector2(c.x + w, c.y), stroke, col);
                    mb.AddLine(new Vector2(c.x - w, c.y + h), new Vector2(c.x + w, c.y + h), stroke, col);
                    break;
                case 4:
                    mb.AddLine(new Vector2(c.x - w, c.y - h), new Vector2(c.x - w, c.y + 0.4f), stroke, col);
                    mb.AddLine(new Vector2(c.x - w, c.y + 0.4f), new Vector2(c.x + w, c.y + 0.4f), stroke, col);
                    mb.AddLine(new Vector2(c.x + w * 0.65f, c.y - h), new Vector2(c.x + w * 0.65f, c.y + h), stroke, col);
                    break;
            }
        }

        static void DrawArcs(HudMeshBuilder mb, List<ProjectedArc> arcs, List<Vector2> pts)
        {
            for (int i = 0; i < arcs.Count; i++)
            {
                var arc = arcs[i];
                if (arc.PointCount < 2) continue;
                mb.AddPolyline(pts, arc.StartIndex, arc.PointCount, arc.Width, arc.Color, closed: true);
            }
        }

        static void DrawChevrons(HudMeshBuilder mb, List<ProjectedChevron> list, float fallbackWidth)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                float w = c.Width > 0f ? c.Width : fallbackWidth;
                mb.AddChevron(c.Left, c.Tip, c.Right, w, c.Color);
            }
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
            bool showZone = rounds.HasCaptureZone && !rounds.Duel.IsPreFight && !rounds.TohnoMansionEvent.Active;
            HudChrome.SetDisplay(roundZoneBar, showZone);
            if (!showZone) return;

            bool zoneSuspended = rounds.ZoneCaptureSuspended;
            bool zoneActive = rounds.IsCaptureZoneActive;
            int mode = zoneActive ? 2 : (zoneSuspended ? 3 : 1);
            if (mode != shownZoneMode)
            {
                shownZoneMode = mode;
                shownZoneActSec = -1;
                HudChrome.SetClass(roundZoneBar, "pending", !zoneActive);
                HudChrome.SetDisplay(zonePending, !zoneActive);
                var activeDisp = zoneActive ? DisplayStyle.Flex : DisplayStyle.None;
                HudChrome.SetDisplay(zoneAlly, activeDisp);
                HudChrome.SetDisplay(zoneDivider, activeDisp);
                HudChrome.SetDisplay(zoneEnemy, activeDisp);
                if (!zoneActive && shownZoneContested) { shownZoneContested = false; HudChrome.SetClass(roundZoneBar, "contested", false); }
                if (mode == 3 && zonePending != null) zonePending.text = "ЗАХВАТ ОТКЛЮЧЁН";
            }
            if (!zoneActive)
            {
                if (zoneSuspended) return;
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

        internal void NotifyLocalRhythmPress(int unitId, in RhythmScaleState state, Ability matchedSlot, bool inZone, float holdSeconds) =>
            hero?.NotifyLocalRhythmPress(unitId, in state, matchedSlot, inZone, holdSeconds);
    }
}
