using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Team-private 3D ground reticle showing the allied Hands pilot's live cursor during Round 16 Triad Duel
    /// (<see cref="DuelPhase.Intro"/> and <see cref="DuelPhase.Fighting"/>):
    /// - Glowing outer aiming ring + rotating crosshair at Hands' cursor position;
    /// - Thin directional sight-line from the allied Duelist hero toward Hands' cursor so Head can read skillshot vectors instantly;
    /// - Pulsing target-lock ring around Hands' hovered (or snap-locked) enemy unit.
    /// Never rendered for the opposing team.
    /// </summary>
    internal static class TriadCursorView
    {
        const int RingSegments = 48;
        const int ScopeFovSegments = 64;
        const float GroundHoverM = 0.08f;
        const float ScopeFovRadiusM = 3.75f;
        const float OuterRadiusM = 0.86f;
        const float InnerRadiusM = 0.30f;
        const float CrossHalfM = 1.15f;
        const float CrossGapM = 0.36f;
        const float TargetRingRadiusM = 1.15f;

        static readonly Color ScopeFovColor = new Color(0.24f, 0.88f, 1.00f, 0.24f);
        static readonly Color ReticleCyan = new Color(0.24f, 0.90f, 1.00f, 0.96f);
        static readonly Color ReticleGold = new Color(1.00f, 0.84f, 0.34f, 0.95f);
        static readonly Color SightLineStart = new Color(0.24f, 0.90f, 1.00f, 0.14f);
        static readonly Color SightLineEnd = new Color(0.24f, 0.90f, 1.00f, 0.58f);
        static readonly Color TargetLockColor = new Color(1.00f, 0.32f, 0.34f, 0.96f);

        static GameObject rootGo;
        static LineRenderer scopeFovRing;
        static LineRenderer outerRing;
        static LineRenderer innerRing;
        static LineRenderer[] crossLines;
        static LineRenderer sightLine;
        static LineRenderer targetRing;
        static Material lineMat;
        static bool reloadHooked;

        static bool hasSmoothedCursor;
        static Num.Vector2 smoothedCursor;
        static int lastShownTeam = -1;

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
        {
            if (!active || world == null || !world.Rounds.Enabled || !world.Rounds.Duel.IsTriadArena)
            {
                HideAll();
                return;
            }
            if (MapWorld.Current != null
                && !string.IsNullOrEmpty(MapWorld.Current.ShownZone)
                && !string.Equals(MapWorld.Current.ShownZone, MapWorld.DuelZone, StringComparison.Ordinal))
            {
                HideAll();
                return;
            }

            var duel = world.Rounds.Duel;
            int viewTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            if ((viewTeam != 0 && viewTeam != 1) || !duel.HasTriadCursorOf(viewTeam))
            {
                HideAll();
                return;
            }

            var duelist = world.GetUnit(duel.DuelistOf(viewTeam));
            if (duelist == null || !duelist.IsAlive)
            {
                HideAll();
                return;
            }

            if (!EnsureObjects()) return;
            if (!rootGo.activeSelf) rootGo.SetActive(true);

            var rawCursor = duel.TriadCursorOf(viewTeam);
            if (!hasSmoothedCursor || lastShownTeam != viewTeam)
            {
                smoothedCursor = rawCursor;
                hasSmoothedCursor = true;
                lastShownTeam = viewTeam;
            }
            else
            {
                float t = 1f - Mathf.Exp(-Mathf.Clamp(dt, 0f, 0.1f) * 32f);
                smoothedCursor = Num.Vector2.Lerp(smoothedCursor, rawCursor, t);
            }

            Vector3 cursorWs = WorldScale.ToWorld(smoothedCursor, GroundHoverM);
            var localRole = views != null && views.Input != null
                ? views.Input.LocalTriadRole
                : (ownUnit != null ? duel.GetTriadRole(ownUnit) : TriadRole.None);
            bool localIsHands = localRole == TriadRole.Hands;

            float now = Time.unscaledTime;
            float pulse = 1f + 0.05f * Mathf.Sin(now * 5.2f);

            // For Head, Legs, and spectators: show Hands' sniper scope aperture ring + crisp cardinal crosshair.
            // For Hands: the full-screen 2D AWP scope overlay already occupies screen center, so hide duplicate 3D center rings.
            bool showCenterReticle = !localIsHands;
            scopeFovRing.enabled = showCenterReticle;
            outerRing.enabled = showCenterReticle;
            innerRing.enabled = showCenterReticle;
            if (showCenterReticle)
            {
                UpdateCircle(scopeFovRing, cursorWs, ScopeFovRadiusM, ScopeFovColor, ScopeFovSegments);
                UpdateCircle(outerRing, cursorWs, OuterRadiusM * pulse, ReticleCyan, RingSegments);
                UpdateCircle(innerRing, cursorWs, InnerRadiusM, ReticleGold, RingSegments);
            }

            // Crisp cardinal sniper crosshair spokes
            for (int i = 0; i < 4; i++)
            {
                var lr = crossLines[i];
                lr.enabled = showCenterReticle;
                if (!showCenterReticle) continue;
                float ang = i * (Mathf.PI * 0.5f);
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                lr.positionCount = 2;
                lr.SetPosition(0, cursorWs + dir * CrossGapM);
                lr.SetPosition(1, cursorWs + dir * (CrossHalfM * pulse));
                lr.startColor = ReticleGold;
                lr.endColor = ReticleCyan;
            }

            // Directional sight-line from allied Duelist to Hands' cursor
            var duelistTr = views != null ? views.Drawn(duelist.Id, out _) : null;
            Vector3 heroWs = duelistTr != null ? duelistTr.position : WorldScale.ToWorld(duelist.Position);
            heroWs.y = cursorWs.y;
            float lineDist = Vector3.Distance(heroWs, cursorWs);
            if (lineDist > OuterRadiusM + 0.35f)
            {
                Vector3 lineDir = (cursorWs - heroWs) / lineDist;
                sightLine.enabled = true;
                sightLine.positionCount = 2;
                sightLine.SetPosition(0, heroWs + lineDir * 0.65f);
                sightLine.SetPosition(1, cursorWs - lineDir * (OuterRadiusM * pulse));
                sightLine.startColor = SightLineStart;
                sightLine.endColor = SightLineEnd;
            }
            else
            {
                sightLine.enabled = false;
            }

            // Target-lock ring on Hands' hovered visible enemy (or closest visible enemy within snap radius)
            Unit lockedTarget = ResolveDisplayLockTarget(world, duelist, duel.TriadHoverTargetOf(viewTeam), rawCursor);
            if (lockedTarget != null)
            {
                var targetTr = views != null ? views.Drawn(lockedTarget.Id, out _) : null;
                Vector3 targetWs = targetTr != null ? targetTr.position : WorldScale.ToWorld(lockedTarget.Position);
                targetWs.y = WorldScale.ToWorld(lockedTarget.Position, GroundHoverM + 0.02f).y;
                float lockPulse = 1f + 0.08f * Mathf.Sin(now * 8.0f);
                targetRing.enabled = true;
                UpdateCircle(targetRing, targetWs, TargetRingRadiusM * lockPulse, TargetLockColor, RingSegments);
            }
            else
            {
                targetRing.enabled = false;
            }
        }

        static Unit ResolveDisplayLockTarget(Simulation world, Unit duelist, int hoverId, Num.Vector2 cursor)
        {
            if (hoverId >= 0 && world.GetUnit(hoverId) is Unit hov && hov.IsAlive
                && duelist.IsSkillOpponent(hov) && world.IsVisibleTo(hov, duelist))
                return hov;

            float maxR2 = DuelState.TriadCursorTargetSnapRadius * DuelState.TriadCursorTargetSnapRadius;
            Unit best = null;
            float bestD2 = float.PositiveInfinity;
            var units = world.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || !duelist.IsSkillOpponent(u) || !world.IsVisibleTo(u, duelist))
                    continue;
                float d2 = Num.Vector2.DistanceSquared(u.Position, cursor);
                if (d2 <= maxR2 && d2 < bestD2)
                {
                    best = u;
                    bestD2 = d2;
                }
            }
            return best;
        }

        static void UpdateCircle(LineRenderer lr, Vector3 center, float radius, Color color, int segments)
        {
            lr.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * (Mathf.PI * 2f);
                lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            lr.startColor = color;
            lr.endColor = color;
        }

        static bool EnsureObjects()
        {
            HookReload();
            if (rootGo != null) return true;

            var shader = ViewRuntimeUtils.ResolveShader(null, "Sprites/Default")
                ?? ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Unlit");
            if (shader == null) return false;

            lineMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            rootGo = new GameObject("TriadCursorView") { hideFlags = HideFlags.HideAndDontSave };

            scopeFovRing = CreateLine(rootGo.transform, "ScopeFovRing", 0.055f, loop: true);
            outerRing = CreateLine(rootGo.transform, "OuterRing", 0.085f, loop: true);
            innerRing = CreateLine(rootGo.transform, "InnerRing", 0.055f, loop: true);
            sightLine = CreateLine(rootGo.transform, "SightLine", 0.055f, loop: false);
            targetRing = CreateLine(rootGo.transform, "TargetLockRing", 0.095f, loop: true);
            targetRing.enabled = false;

            crossLines = new LineRenderer[4];
            for (int i = 0; i < 4; i++)
                crossLines[i] = CreateLine(rootGo.transform, $"Cross_{i}", 0.065f, loop: false);

            return true;
        }

        static LineRenderer CreateLine(Transform parent, string name, float width, bool loop)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMat;
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.TransformZ;
            lr.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lr.sortingOrder = 50;
            return lr;
        }

        internal static void HideAll()
        {
            hasSmoothedCursor = false;
            lastShownTeam = -1;
            if (rootGo != null && rootGo.activeSelf)
                rootGo.SetActive(false);
        }

        internal static void Dispose()
        {
            hasSmoothedCursor = false;
            lastShownTeam = -1;
            if (rootGo != null)
            {
                ViewRuntimeUtils.DestroySafe(rootGo);
                rootGo = null;
            }
            scopeFovRing = null;
            outerRing = null;
            innerRing = null;
            sightLine = null;
            targetRing = null;
            crossLines = null;
            if (lineMat != null)
            {
                ViewRuntimeUtils.DestroySafe(lineMat);
                lineMat = null;
            }
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }
    }
}
