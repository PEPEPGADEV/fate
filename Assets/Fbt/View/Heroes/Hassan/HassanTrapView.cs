using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Standalone View presentation controller for Hassan's mounted <see cref="Loadouts.KnifeTrap"/> objective units:
    /// draws a 3-dirk cluster embedded directly into the target building, tree trunk, or wall surface,
    /// shifting from solid steel during the initial 5 s reveal window to a translucent spectral silhouette
    /// once normal invisibility engages (completely hidden from enemies without True Sight).
    /// </summary>
    internal sealed class HassanTrapView : IUnitLoadoutView
    {
        const float MountHeightMeters = 1.18f;
        const float LowFenceMountHeightMeters = 0.56f;
        const float Max3DSnapMeters = 1.25f;

        public bool UsesEmptyModelRoot => true;

        bool drawNow;
        bool hasCachedSurface;
        System.Numerics.Vector2 cachedTrapSimPos;
        System.Numerics.Vector2 cachedSurfaceSimPos;
        System.Numerics.Vector2 cachedNormalSim;
        HassanTrapSurfaceKind cachedSurfaceKind;
        Vector3 surfaceWorldPos;
        Vector3 outwardNormal;
        bool isStealthed;
        float revealFraction;
        bool isFriendlyViewer;
        float fxClock;

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            if (resetActive)
            {
                drawNow = false;
                hasCachedSurface = false;
            }
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            drawNow = false;
            hasCachedSurface = false;
        }

        public bool StepHeroView(
            UnitViews owner,
            Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit,
            Unit ownUnit,
            float unitSpeed)
        {
            drawNow = false;
            if (owner != null)
                HassanDirkFx.EnsureAssets(owner.ResolveHassanModel(0));

            if (hidden || unit == null || !unit.IsAlive || drawnWorld == null)
                return false;

            var trap = HassanKnifeTrapAbility.Of(unit);
            if (trap == null || !trap.Armed)
            {
                hasCachedSurface = false;
                return false;
            }

            if (!hasCachedSurface
                || cachedSurfaceKind != trap.SurfaceKind
                || System.Numerics.Vector2.DistanceSquared(cachedSurfaceSimPos, trap.SurfacePosition) > 1f
                || System.Numerics.Vector2.DistanceSquared(cachedTrapSimPos, unit.Position) > 1f
                || System.Numerics.Vector2.DistanceSquared(cachedNormalSim, trap.OutwardNormal) > 1e-4f)
            {
                ResolveMountedWorldPose(unit.Position, trap, out surfaceWorldPos, out outwardNormal);
                cachedTrapSimPos = unit.Position;
                cachedSurfaceSimPos = trap.SurfacePosition;
                cachedNormalSim = trap.OutwardNormal;
                cachedSurfaceKind = trap.SurfaceKind;
                hasCachedSurface = true;
            }

            isStealthed = trap.IsStealthedFor(unit);
            revealFraction = trap.RevealTotal > 1e-4f
                ? Mathf.Clamp01(trap.RevealRemaining / trap.RevealTotal)
                : 0f;
            isFriendlyViewer = ownUnit == null || drawnWorld.AreAllies(unit, ownUnit);
            drawNow = true;
            return false;
        }

        static void ResolveMountedWorldPose(
            System.Numerics.Vector2 walkableSimPos,
            HassanKnifeTrapAbility trap,
            out Vector3 worldPos,
            out Vector3 worldNormal)
        {
            float wx = walkableSimPos.X * WorldScale.MetersPerUnit;
            float wz = walkableSimPos.Y * WorldScale.MetersPerUnit;
            float navGroundY = WorldScale.GroundY(wx, wz);
            var mw = MapWorld.Current;
            float groundY = mw != null && mw.TrySampleVisualGroundY(wx, wz, navGroundY, out float visGroundY)
                ? visGroundY
                : navGroundY;

            Vector3 surfFlat = WorldScale.ToWorldFlat(trap.SurfacePosition);
            Vector3 rawNorm = new Vector3(trap.OutwardNormal.X, 0f, trap.OutwardNormal.Y);
            Vector3 fallbackNrm = rawNorm.sqrMagnitude > 1e-4f ? rawNorm.normalized : Vector3.forward;

            if (mw != null && trap.SurfaceKind != HassanTrapSurfaceKind.Tree)
            {
                Vector3 surf = new Vector3(surfFlat.x, groundY + MountHeightMeters, surfFlat.z);
                if (mw.TryValidateFlatWallFace(surf, fallbackNrm, groundY, 0.34f, out var flatHit, out var flatN))
                {
                    float dx = flatHit.x - surf.x, dz = flatHit.z - surf.z;
                    if (dx * dx + dz * dz <= Max3DSnapMeters * Max3DSnapMeters)
                    {
                        worldNormal = flatN;
                        worldPos = new Vector3(flatHit.x, groundY + MountHeightMeters, flatHit.z) + flatN * 0.03f;
                        return;
                    }
                }

                // Snap onto actual 3D facade/fence front face from the walkable street side so overhanging walls never bury the dirks,
                // and low concrete fence plinths/retaining walls drop the mount height to 0.56 m instead of floating in empty air.
                Vector3 toSurf = new Vector3(surfFlat.x - wx, 0f, surfFlat.z - wz);
                Vector3 inDir = toSurf.sqrMagnitude > 1e-4f ? toSurf.normalized : -fallbackNrm;
                if (TryProbeFrontFace(mw, wx, wz, surfFlat, groundY, MountHeightMeters, inDir, fallbackNrm, out worldPos, out worldNormal)
                    || TryProbeFrontFace(mw, wx, wz, surfFlat, groundY, LowFenceMountHeightMeters, inDir, fallbackNrm, out worldPos, out worldNormal))
                {
                    return;
                }
            }

            worldNormal = fallbackNrm;
            worldPos = new Vector3(surfFlat.x, groundY + MountHeightMeters, surfFlat.z);
        }

        static bool TryProbeFrontFace(
            MapWorld mw,
            float streetX,
            float streetZ,
            Vector3 surfFlat,
            float groundY,
            float mountH,
            Vector3 inDir,
            Vector3 fallbackOutNrm,
            out Vector3 worldPos,
            out Vector3 worldNormal)
        {
            worldPos = default;
            worldNormal = fallbackOutNrm;
            Vector3 start = new Vector3(streetX, groundY + mountH, streetZ) - inDir * 0.85f;
            if (!mw.TryRayObstacle(new Ray(start, inDir), start, 3.2f, out var hit, out var rawHitN))
                return false;

            float dx = hit.x - surfFlat.x, dz = hit.z - surfFlat.z;
            if (dx * dx + dz * dz > Max3DSnapMeters * Max3DSnapMeters || Mathf.Abs(rawHitN.y) >= 0.60f)
                return false;

            Vector3 hN = new Vector3(rawHitN.x, 0f, rawHitN.z);
            if (hN.sqrMagnitude < 1e-4f) return false;
            hN.Normalize();
            if (Vector3.Dot(hN, -inDir) < 0.15f)
                hN = fallbackOutNrm;

            worldNormal = hN;
            worldPos = new Vector3(hit.x, groundY + mountH, hit.z) + hN * 0.03f;
            return true;
        }

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            if (!drawNow) return;
            if (owner == null || !owner.wasWorldPaused)
            {
                float baseDt = owner != null ? owner.frameDt : Time.deltaTime;
                float scale = e?.CurrentUnit != null ? e.CurrentUnit.TimeScale : ViewClock.GlobalTimeScale;
                fxClock += baseDt * Mathf.Max(0f, scale);
            }

            HassanDirkFx.DrawTrapDirkCluster(
                surfaceWorldPos,
                outwardNormal,
                isStealthed,
                revealFraction,
                fxClock,
                isFriendlyViewer);
        }
    }
}
