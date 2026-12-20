using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Resolved 3D contact sample on a Fuyuki building for either a walkable low roof perch
    /// or an exterior facade wall-cling / wall-kick (offset cleanly outside walls and balconies).
    /// </summary>
    public struct BuildingSurfaceSample
    {
        /// <summary>Building id in <see cref="MapNavGrid.Buildings"/>.</summary>
        public int BuildingId;
        /// <summary>Safe unit position in sim XY (roof top for roof-perch; offset outside facade for wall-cling/kick).</summary>
        public Num.Vector2 Pos;
        /// <summary>Exact 3D surface contact position in sim XY (roof point or concrete/balcony facade point).</summary>
        public Num.Vector2 SurfacePos;
        /// <summary>Exact height above <see cref="WorldScale.GroundY"/> at <see cref="Pos"/> in sim units.</summary>
        public float HeightUnits;
        /// <summary>Outward horizontal wall unit normal in sim XY (zero for walkable roof-perch).</summary>
        public Num.Vector2 OutwardNormal;
        /// <summary>True for exterior facade wall-cling / wall-kick; false for walkable low roof perch.</summary>
        public bool IsWallCling;
        /// <summary>True when a real 3D building mesh hit produced this sample.</summary>
        public bool HitMesh;
        /// <summary>Building's cached true roof top height above ground in sim units.</summary>
        public float RoofTopUnits;
    }

    public sealed partial class MapWorld
    {
        const float MaxRoofPerchHeightUnits = 500f;
        const float MinRoofPerchHeightUnits = 120f;
        const float MinRoofNormalY = 0.52f;
        const float WallStandOffUnits = 42f;
        const float RoofClearanceRadiusMeters = 0.36f;
        const float RoofClearanceMaxUpMeters = 0.72f;
        const float RoofClearanceMaxDropMeters = 0.75f;

        bool buildingVisualsBuilt;
        Renderer[][] buildingRenderers = Array.Empty<Renderer[]>();
        Bounds[] buildingBounds = Array.Empty<Bounds>();
        float[] buildingRoofTopUnits = Array.Empty<float>();
        bool[] buildingRoofPerchable = Array.Empty<bool>();
        int[] occluderBuildingIds = Array.Empty<int>();

        void ClearBuildingVisualCache()
        {
            buildingVisualsBuilt = false;
            buildingRenderers = Array.Empty<Renderer[]>();
            buildingBounds = Array.Empty<Bounds>();
            buildingRoofTopUnits = Array.Empty<float>();
            buildingRoofPerchable = Array.Empty<bool>();
            occluderBuildingIds = Array.Empty<int>();
        }

        void EnsureBuildingVisualCache()
        {
            if (buildingVisualsBuilt) return;
            buildingVisualsBuilt = true;

            int bCount = nav != null && nav.IsLoaded ? nav.BuildingCount : 0;
            if (bCount <= 0)
            {
                buildingRenderers = Array.Empty<Renderer[]>();
                buildingBounds = Array.Empty<Bounds>();
                buildingRoofTopUnits = Array.Empty<float>();
                buildingRoofPerchable = Array.Empty<bool>();
                occluderBuildingIds = Array.Empty<int>();
                return;
            }

            EnsureGrappleObstacles();

            var perBuilding = new List<Renderer>[bCount];
            buildingBounds = new Bounds[bCount];
            buildingRoofTopUnits = new float[bCount];
            buildingRoofPerchable = new bool[bCount];
            var hasBounds = new bool[bCount];
            occluderBuildingIds = new int[occluders.Count];
            Array.Fill(occluderBuildingIds, -1);

            for (int i = 0; i < occluders.Count; i++)
            {
                var occ = occluders[i];
                if (occ.Renderer == null) continue;
                int matchedId = MatchOccluderToBuilding(occ);
                occluderBuildingIds[i] = matchedId;
                if (matchedId < 0 || matchedId >= bCount) continue;

                perBuilding[matchedId] ??= new List<Renderer>(2);
                perBuilding[matchedId].Add(occ.Renderer);
                if (!hasBounds[matchedId])
                {
                    buildingBounds[matchedId] = occ.WorldBounds;
                    hasBounds[matchedId] = true;
                }
                else
                {
                    buildingBounds[matchedId].Encapsulate(occ.WorldBounds);
                }
            }

            float s = WorldScale.MetersPerUnit;
            buildingRenderers = new Renderer[bCount][];
            for (int b = 0; b < bCount; b++)
            {
                buildingRenderers[b] = perBuilding[b] != null ? perBuilding[b].ToArray() : Array.Empty<Renderer>();
                var def = nav.GetBuilding(b);
                if (def == null) continue;

                string zoneName = ZoneNameForId(def.Zone);
                float groundY = GroundHeightWorld(def.Center.X * s, def.Center.Y * s);
                if (!float.IsFinite(groundY)) groundY = def.GroundZ * s;

                // Probe true 3D roof height across a 3x3 interior grid (catches merged static chunks too!).
                // Prefer roof-sloped surfaces (n.y >= MinRoofNormalY) over thin vertical spires/TV antennas.
                float probedTopY = float.NegativeInfinity;
                float probedFlatTopY = float.NegativeInfinity;
                bool hasFlatTop = false;
                float minX = def.Min.X * s;
                float maxX = def.Max.X * s;
                float minZ = def.Min.Y * s;
                float maxZ = def.Max.Y * s;
                float spanX = maxX - minX;
                float spanZ = maxZ - minZ;

                for (int iz = 0; iz < 3; iz++)
                {
                    float vz = minZ + spanZ * (0.22f + iz * 0.28f);
                    for (int ix = 0; ix < 3; ix++)
                    {
                        float vx = minX + spanX * (0.22f + ix * 0.28f);
                        if (TryRayBuildingTopDown(vx, vz, zoneName, groundY + 0.80f, out var hit, out var n))
                        {
                            if (hit.y > probedTopY) probedTopY = hit.y;
                            if (n.y >= MinRoofNormalY)
                            {
                                hasFlatTop = true;
                                if (hit.y > probedFlatTopY) probedFlatTopY = hit.y;
                            }
                        }
                    }
                }

                if (hasBounds[b])
                {
                    var bc = buildingBounds[b].center;
                    if (TryRayBuildingTopDown(bc.x, bc.z, zoneName, groundY + 0.80f, out var cHit, out var cN))
                    {
                        if (cHit.y > probedTopY) probedTopY = cHit.y;
                        if (cN.y >= MinRoofNormalY)
                        {
                            hasFlatTop = true;
                            if (cHit.y > probedFlatTopY) probedFlatTopY = cHit.y;
                        }
                    }
                }

                float bestRoofY = hasFlatTop ? probedFlatTopY : probedTopY;
                bool hasProbedHit = !float.IsNegativeInfinity(bestRoofY);
                if (!hasBounds[b])
                {
                    float topY = hasProbedHit ? Mathf.Max(bestRoofY, groundY + 2.4f) : groundY + 5.0f;
                    var bMin = new Vector3(minX, groundY, minZ);
                    var bMax = new Vector3(Mathf.Max(minX + 1.2f, maxX), topY, Mathf.Max(minZ + 1.2f, maxZ));
                    var bounds = new Bounds();
                    bounds.SetMinMax(bMin, bMax);
                    buildingBounds[b] = bounds;
                }
                else if (hasProbedHit && bestRoofY > buildingBounds[b].max.y)
                {
                    var bounds = buildingBounds[b];
                    bounds.Encapsulate(new Vector3(bounds.center.x, bestRoofY, bounds.center.z));
                    buildingBounds[b] = bounds;
                }

                // Use real probed roof tile height when available (ignores TV antennas inflating occluder bounds).
                float finalTopY = hasProbedHit ? bestRoofY : buildingBounds[b].max.y;
                float roofUnits = Mathf.Max(0f, (finalTopY - groundY) / s);
                buildingRoofTopUnits[b] = roofUnits;
                buildingRoofPerchable[b] = roofUnits >= MinRoofPerchHeightUnits
                    && roofUnits <= MaxRoofPerchHeightUnits
                    && (hasFlatTop || !hasProbedHit);
            }
        }

        int MatchOccluderToBuilding(OccluderEntry occ)
        {
            var wb = occ.WorldBounds;
            var center = wb.center;
            var ext = wb.extents;
            Span<int> candidates = stackalloc int[5];
            int count = 0;

            SampleBuildingCandidate(center.x, center.z, occ.Zone, candidates, ref count);
            SampleBuildingCandidate(center.x - ext.x * 0.45f, center.z - ext.z * 0.45f, occ.Zone, candidates, ref count);
            SampleBuildingCandidate(center.x + ext.x * 0.45f, center.z - ext.z * 0.45f, occ.Zone, candidates, ref count);
            SampleBuildingCandidate(center.x - ext.x * 0.45f, center.z + ext.z * 0.45f, occ.Zone, candidates, ref count);
            SampleBuildingCandidate(center.x + ext.x * 0.45f, center.z + ext.z * 0.45f, occ.Zone, candidates, ref count);

            if (count > 0)
            {
                int bestId = candidates[0];
                int bestVotes = 1;
                for (int i = 0; i < count; i++)
                {
                    int votes = 0;
                    for (int j = 0; j < count; j++)
                        if (candidates[j] == candidates[i]) votes++;
                    if (votes > bestVotes)
                    {
                        bestVotes = votes;
                        bestId = candidates[i];
                    }
                }
                return bestId;
            }

            var simCenter = WorldScale.ToSim(center);
            if (nav.TryFindBuildingAtOrNear(simCenter, maxDist: 96f, out var nearDef)
                && string.Equals(ZoneNameForId(nearDef.Zone), occ.Zone, StringComparison.Ordinal))
                return nearDef.Id;
            return -1;
        }

        void SampleBuildingCandidate(float wx, float wz, string occZone, Span<int> candidates, ref int count)
        {
            var sim = WorldScale.ToSim(new Vector3(wx, 0f, wz));
            nav.CellOf(sim.X, sim.Y, out int c, out int r);
            int id = nav.GetBuildingIdAtCell(c, r);
            if (id >= 0 && nav.GetBuilding(id) is MapBuildingDef def
                && string.Equals(ZoneNameForId(def.Zone), occZone, StringComparison.Ordinal))
            {
                candidates[count++] = id;
            }
        }

        /// <summary>Returns the cached 3D building <see cref="Renderer"/> array associated with <paramref name="buildingId"/>.</summary>
        public Renderer[] GetBuildingRenderers(int buildingId)
        {
            EnsureBuildingVisualCache();
            return (uint)buildingId < (uint)buildingRenderers.Length ? buildingRenderers[buildingId] : Array.Empty<Renderer>();
        }

        /// <summary>Returns the world-space bounding box of building <paramref name="buildingId"/> (including probed roof top Y for merged static batches).</summary>
        public bool TryGetBuildingBounds(int buildingId, out Bounds bounds)
        {
            EnsureBuildingVisualCache();
            if ((uint)buildingId < (uint)buildingBounds.Length && buildingBounds[buildingId].size.sqrMagnitude > 1e-4f)
            {
                bounds = buildingBounds[buildingId];
                return true;
            }
            bounds = default;
            return false;
        }

        /// <summary>Returns the cached true 3D roof height above ground in sim units for <paramref name="buildingId"/>.</summary>
        public bool TryGetBuildingRoofHeightUnits(int buildingId, out float roofHeightUnits)
        {
            EnsureBuildingVisualCache();
            if ((uint)buildingId < (uint)buildingRoofTopUnits.Length && buildingRoofTopUnits[buildingId] > 1f)
            {
                roofHeightUnits = buildingRoofTopUnits[buildingId];
                return true;
            }
            roofHeightUnits = 0f;
            return false;
        }

        /// <summary>Returns true if <paramref name="buildingId"/> is a low walkable Roof-Perch building (&lt;= 500 u with flat/walkable top).</summary>
        public bool IsBuildingRoofPerchable(int buildingId)
        {
            EnsureBuildingVisualCache();
            return (uint)buildingId < (uint)buildingRoofPerchable.Length && buildingRoofPerchable[buildingId];
        }

        /// <summary>
        /// Picks a map building under <paramref name="ray"/> (raycasting 3D individual occluders AND all active-zone
        /// cached 3D building bounds including merged static batches, before falling back to <paramref name="groundSim"/>).
        /// </summary>
        public bool TryPickBuilding(Ray ray, Num.Vector2 groundSim, out int buildingId, out Renderer[] renderers)
        {
            buildingId = -1;
            renderers = Array.Empty<Renderer>();
            if (nav == null || !nav.IsLoaded || nav.BuildingCount == 0) return false;
            EnsureBuildingVisualCache();

            string activeZone = string.IsNullOrEmpty(shownZone) ? ArenaZone : shownZone;
            float bestOccDist = float.PositiveInfinity;
            int bestOccId = -1;

            for (int i = 0; i < occluders.Count; i++)
            {
                int bId = i < occluderBuildingIds.Length ? occluderBuildingIds[i] : -1;
                if (bId < 0) continue;
                var occ = occluders[i];
                if (occ.Renderer == null || !occ.Renderer.enabled || !occ.Renderer.gameObject.activeInHierarchy) continue;
                if (!string.Equals(occ.Zone, activeZone, StringComparison.Ordinal)) continue;
                if (!occ.WorldBounds.IntersectRay(ray, out float bDist) || bDist < 0f || bDist >= bestOccDist) continue;

                var w2l = occ.Renderer.transform.worldToLocalMatrix;
                var localOrig = w2l.MultiplyPoint3x4(ray.origin);
                var localDir = w2l.MultiplyVector(ray.direction);
                float localLen = localDir.magnitude;
                if (localLen < 1e-6f) continue;
                var localRay = new Ray(localOrig, localDir / localLen);
                if (!occ.LocalBounds.IntersectRay(localRay, out float localDist) || localDist < 0f) continue;

                float worldDist = localDist / localLen;
                if (worldDist < bestOccDist)
                {
                    bestOccDist = worldDist;
                    bestOccId = bId;
                }
            }

            // Also test ALL active-zone cached 3D building bounds (catches the 40/78 merged static-batch buildings!).
            float bestBoundsDist = float.PositiveInfinity;
            int bestBoundsId = -1;
            float cellHalf = nav.Cell * 0.5f;
            int bCount = nav.BuildingCount;
            for (int b = 0; b < bCount; b++)
            {
                var def = nav.GetBuilding(b);
                if (def == null || !string.Equals(ZoneNameForId(def.Zone), activeZone, StringComparison.Ordinal))
                    continue;
                if ((uint)b >= (uint)buildingBounds.Length || buildingBounds[b].size.sqrMagnitude < 1e-4f)
                    continue;
                if (!buildingBounds[b].IntersectRay(ray, out float bDist) || bDist < 0f || bDist >= bestBoundsDist)
                    continue;

                // Reject empty AABB corners of L-shaped merged buildings so street clicks pass through cleanly.
                if (buildingRenderers[b].Length == 0)
                {
                    var hitSim = WorldScale.ToSim(ray.origin + ray.direction * bDist);
                    nav.CellOf(hitSim.X, hitSim.Y, out int hc, out int hr);
                    if (nav.GetBuildingIdAtCell(hc, hr) != b
                        && def.DistanceToEdgeSq(hitSim, cellHalf, out _) > 130f * 130f)
                    {
                        continue;
                    }
                }

                bestBoundsDist = bDist;
                bestBoundsId = b;
            }

            int bestId;
            if (bestOccId >= 0 && bestBoundsId >= 0)
                bestId = bestOccDist <= bestBoundsDist + 0.35f ? bestOccId : bestBoundsId;
            else if (bestOccId >= 0)
                bestId = bestOccId;
            else
                bestId = bestBoundsId;

            if (bestId < 0 && float.IsFinite(groundSim.X) && float.IsFinite(groundSim.Y)
                && nav.TryFindBuildingAtOrNear(groundSim, maxDist: 110f, out var nearB)
                && string.Equals(ZoneNameForId(nearB.Zone), activeZone, StringComparison.Ordinal))
            {
                bestId = nearB.Id;
            }

            if (bestId < 0) return false;
            buildingId = bestId;
            renderers = GetBuildingRenderers(bestId);
            return true;
        }

        /// <summary>
        /// Samples an exact 3D placement point on <paramref name="buildingId"/>:
        /// returns a walkable low Roof-Perch when <paramref name="forceWallCling"/> is false and the building has a clear
        /// low roof (&lt;= 500 u with upward normal &gt;= 0.65 and clearance), or an Exterior Wall-Cling / Wall-Kick point
        /// offset cleanly outside the real 3D facade and protruding balconies along the outward wall normal.
        /// </summary>
        public bool TrySampleBuildingSurface(
            int buildingId,
            Num.Vector2 originSim,
            Num.Vector2 clickSim,
            float maxRange,
            bool forceWallCling,
            out BuildingSurfaceSample sample,
            Ray? pickRay = null)
        {
            sample = default;
            if (nav == null || !nav.IsLoaded) return false;
            var def = nav.GetBuilding(buildingId);
            if (def == null) return false;

            EnsureBuildingVisualCache();
            float s = WorldScale.MetersPerUnit;
            string zoneName = ZoneNameForId(def.Zone);

            Bounds bBounds = buildingBounds[buildingId];
            float groundY = GroundHeightWorld(def.Center.X * s, def.Center.Y * s);
            if (!float.IsFinite(groundY)) groundY = def.GroundZ * s;

            // Union XZ footprint of nav building cells and 3D occluder bounds.
            Bounds unionBounds = bBounds;
            unionBounds.Encapsulate(new Vector3(def.Min.X * s, groundY, def.Min.Y * s));
            unionBounds.Encapsulate(new Vector3(def.Max.X * s, bBounds.max.y, def.Max.Y * s));
            float roofTopUnits = (uint)buildingRoofTopUnits.Length > (uint)buildingId && buildingRoofTopUnits[buildingId] > 1f
                ? buildingRoofTopUnits[buildingId]
                : Mathf.Max(260f, (unionBounds.max.y - groundY) / s);

            // Resolve player aim point on the building: prefer 3D pickRay intersection on tall buildings so clicking
            // the front facade does not inherit a ground click behind the building.
            Num.Vector2 aimSim = float.IsFinite(clickSim.X) && float.IsFinite(clickSim.Y) ? clickSim : def.Center;
            bool hitPickRayOnSideFace = false;
            Vector2 pickRaySideNormalXZ = default;
            if (pickRay.HasValue)
            {
                var expandedPick = unionBounds;
                expandedPick.Expand(new Vector3(0.4f, 0.4f, 0.4f));
                if (expandedPick.IntersectRay(pickRay.Value, out float pickT) && pickT >= 0f)
                {
                    var rayHit = pickRay.Value.origin + pickRay.Value.direction * pickT;
                    aimSim = WorldScale.ToSim(rayHit);
                    bool hitTopFace = rayHit.y >= expandedPick.max.y - 0.18f;
                    if (!hitTopFace)
                    {
                        float dMinX = Mathf.Abs(rayHit.x - expandedPick.min.x);
                        float dMaxX = Mathf.Abs(rayHit.x - expandedPick.max.x);
                        float dMinZ = Mathf.Abs(rayHit.z - expandedPick.min.z);
                        float dMaxZ = Mathf.Abs(rayHit.z - expandedPick.max.z);
                        float minD = Mathf.Min(Mathf.Min(dMinX, dMaxX), Mathf.Min(dMinZ, dMaxZ));
                        if (minD == dMinX) pickRaySideNormalXZ = Vector2.left;
                        else if (minD == dMaxX) pickRaySideNormalXZ = Vector2.right;
                        else if (minD == dMinZ) pickRaySideNormalXZ = Vector2.down;
                        else pickRaySideNormalXZ = Vector2.up;
                        hitPickRayOnSideFace = true;
                    }
                }
            }

            // 1. Walkable low Roof-Perch (low 1-2 story houses / kiosks / containers with clear flat or pitched roof).
            if (!forceWallCling && IsBuildingRoofPerchable(buildingId))
            {
                if (TrySampleRoofPerch(buildingId, def, unionBounds, zoneName, originSim, aimSim, maxRange, roofTopUnits, out sample))
                    return true;
            }

            // 2. Exterior Wall-Cling / Wall-Kick (tall/balcony buildings, obstructed roofs, or Q bounce nodes).
            return TrySampleExteriorWall(
                buildingId, def, unionBounds, zoneName, originSim, aimSim, maxRange,
                forceWallCling, hitPickRayOnSideFace, pickRaySideNormalXZ, pickRay, roofTopUnits, out sample);
        }

        bool TrySampleRoofPerch(
            int buildingId,
            MapBuildingDef def,
            Bounds unionBounds,
            string zoneName,
            Num.Vector2 originSim,
            Num.Vector2 aimSim,
            float maxRange,
            float roofTopUnits,
            out BuildingSurfaceSample sample)
        {
            sample = default;
            float s = WorldScale.MetersPerUnit;
            float cellHalf = nav.Cell * 0.5f;

            def.DistanceToEdgeSq(aimSim, cellHalf, out var wallAim);
            def.DistanceToEdgeSq(originSim, cellHalf, out var wallOrigin);
            var anchor = (maxRange <= 0f || Num.Vector2.DistanceSquared(originSim, wallAim) <= maxRange * maxRange)
                ? aimSim
                : wallOrigin;

            var bCenterSim = new Num.Vector2(unionBounds.center.x / s, unionBounds.center.z / s);
            float insetX = Mathf.Min(0.65f, unionBounds.extents.x * 0.32f);
            float insetZ = Mathf.Min(0.65f, unionBounds.extents.z * 0.32f);
            float clampMinX = unionBounds.min.x + insetX;
            float clampMaxX = unionBounds.max.x - insetX;
            float clampMinZ = unionBounds.min.z + insetZ;
            float clampMaxZ = unionBounds.max.z - insetZ;
            if (clampMinX > clampMaxX) clampMinX = clampMaxX = unionBounds.center.x;
            if (clampMinZ > clampMaxZ) clampMinZ = clampMaxZ = unionBounds.center.z;

            var preferred = new Num.Vector2(
                Mathf.Clamp(anchor.X * s, clampMinX, clampMaxX) / s,
                Mathf.Clamp(anchor.Y * s, clampMinZ, clampMaxZ) / s);

            float halfX = Mathf.Max(0.2f, (clampMaxX - clampMinX) * 0.5f) / s;
            float halfZ = Mathf.Max(0.2f, (clampMaxZ - clampMinZ) * 0.5f) / s;

            Span<Num.Vector2> candidates = stackalloc Num.Vector2[12];
            candidates[0] = preferred;
            candidates[1] = Num.Vector2.Lerp(preferred, bCenterSim, 0.45f);
            candidates[2] = bCenterSim;
            candidates[3] = def.Center;
            candidates[4] = new Num.Vector2(bCenterSim.X + halfX * 0.45f, bCenterSim.Y);
            candidates[5] = new Num.Vector2(bCenterSim.X - halfX * 0.45f, bCenterSim.Y);
            candidates[6] = new Num.Vector2(bCenterSim.X, bCenterSim.Y + halfZ * 0.45f);
            candidates[7] = new Num.Vector2(bCenterSim.X, bCenterSim.Y - halfZ * 0.45f);
            candidates[8] = new Num.Vector2(bCenterSim.X + halfX * 0.45f, bCenterSim.Y + halfZ * 0.45f);
            candidates[9] = new Num.Vector2(bCenterSim.X - halfX * 0.45f, bCenterSim.Y + halfZ * 0.45f);
            candidates[10] = new Num.Vector2(bCenterSim.X + halfX * 0.45f, bCenterSim.Y - halfZ * 0.45f);
            candidates[11] = new Num.Vector2(bCenterSim.X - halfX * 0.45f, bCenterSim.Y - halfZ * 0.45f);

            float refGroundY = SafeGroundHeightWorld(unionBounds.center.x, unionBounds.center.z, def);
            float probedRoofY = refGroundY + roofTopUnits * s;
            float maxDistSq = maxRange > 0f ? (maxRange + 280f) * (maxRange + 280f) : float.PositiveInfinity;

            // Pass 0: strict upper roof slope (preferred near aim/ridge); Pass 1: wider sloped/peaked ridge fallback.
            for (int pass = 0; pass < 2; pass++)
            {
                float minNormalY = pass == 0 ? 0.55f : 0.48f;
                float maxDropFromTop = pass == 0 ? 1.65f : 2.35f;
                int minSupported = pass == 0 ? 3 : 2;
                float minRelUnits = Mathf.Max(MinRoofPerchHeightUnits, roofTopUnits * (pass == 0 ? 0.55f : 0.45f));

                for (int i = 0; i < candidates.Length; i++)
                {
                    var cand = candidates[i];
                    if (Num.Vector2.DistanceSquared(originSim, cand) > maxDistSq) continue;

                    float wx = cand.X * s;
                    float wz = cand.Y * s;
                    if (TryValidateRoofPerchPoint(wx, wz, zoneName, def, probedRoofY, minNormalY, maxDropFromTop, minSupported, out float hitY))
                    {
                        float groundY = SafeGroundHeightWorld(wx, wz, def);
                        float relUnits = (hitY - groundY) / s;
                        if (relUnits >= minRelUnits && relUnits <= MaxRoofPerchHeightUnits)
                        {
                            sample = new BuildingSurfaceSample
                            {
                                BuildingId = buildingId,
                                Pos = cand,
                                SurfacePos = cand,
                                HeightUnits = relUnits,
                                OutwardNormal = Num.Vector2.Zero,
                                IsWallCling = false,
                                HitMesh = true,
                                RoofTopUnits = roofTopUnits,
                            };
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        bool TryValidateRoofPerchPoint(
            float wx,
            float wz,
            string zoneName,
            MapBuildingDef def,
            float probedRoofY,
            float minNormalY,
            float maxDropFromTop,
            int minSupported,
            out float hitY)
        {
            hitY = 0f;
            float groundY = SafeGroundHeightWorld(wx, wz, def);
            if (!TryRayBuildingTopDown(wx, wz, zoneName, groundY + 0.80f, out var hit, out var normal))
                return false;

            if (normal.y < minNormalY) return false;
            if (hit.y < probedRoofY - maxDropFromTop) return false;

            // 4-point perimeter clearance check: accepts 30-55 deg pitched tile roofs while rejecting vertical walls/parapets
            // (height jumps > 0.72m within 0.36m) and ensuring boots stay firmly supported on the roof.
            int supported = 0;
            ReadOnlySpan<float> ox = stackalloc float[4] { RoofClearanceRadiusMeters, -RoofClearanceRadiusMeters, 0f, 0f };
            ReadOnlySpan<float> oz = stackalloc float[4] { 0f, 0f, RoofClearanceRadiusMeters, -RoofClearanceRadiusMeters };
            for (int k = 0; k < 4; k++)
            {
                float nx = wx + ox[k];
                float nz = wz + oz[k];
                if (TryRayBuildingTopDown(nx, nz, zoneName, groundY + 0.50f, out var nHit, out _))
                {
                    if (nHit.y > hit.y + RoofClearanceMaxUpMeters)
                        return false;
                    if (nHit.y >= hit.y - RoofClearanceMaxDropMeters)
                        supported++;
                }
            }

            if (supported < minSupported) return false;
            hitY = hit.y;
            return true;
        }

        bool TrySampleExteriorWall(
            int buildingId,
            MapBuildingDef def,
            Bounds unionBounds,
            string zoneName,
            Num.Vector2 originSim,
            Num.Vector2 aimSim,
            float maxRange,
            bool forceWallCling,
            bool hitPickRayOnSideFace,
            Vector2 pickRaySideNormalXZ,
            Ray? pickRay,
            float roofTopUnits,
            out BuildingSurfaceSample sample)
        {
            float s = WorldScale.MetersPerUnit;
            float cellHalf = nav.Cell * 0.5f;

            def.DistanceToEdgeSq(originSim, cellHalf, out var wallOrigin);

            var centerXZ = new Vector2(unionBounds.center.x, unionBounds.center.z);
            var originXZ = new Vector2(originSim.X * s, originSim.Y * s);
            var aimXZ = new Vector2(aimSim.X * s, aimSim.Y * s);
            var originEdgeXZ = new Vector2(wallOrigin.X * s, wallOrigin.Y * s);

            float groundAtCenter = SafeGroundHeightWorld(unionBounds.center.x, unionBounds.center.z, def);
            float estClingHeightU = forceWallCling
                ? Mathf.Clamp(roofTopUnits * 0.65f, 165f, 260f)
                : Mathf.Clamp(roofTopUnits * 0.45f, 220f, 300f);
            if (roofTopUnits > 160f && estClingHeightU > roofTopUnits - 60f)
                estClingHeightU = Mathf.Max(150f, roofTopUnits - 60f);

            // Compute signed displacement from unionBounds to originXZ so we always know which exterior face(s)
            // genuinely face the launch origin (prevents the 55-deg camera's South-face raycast from ever picking
            // a building's far/back wall or a perpendicular sidewalk when bouncing across an alley!).
            float dxOut = originXZ.x < unionBounds.min.x ? originXZ.x - unionBounds.min.x
                : (originXZ.x > unionBounds.max.x ? originXZ.x - unionBounds.max.x : 0f);
            float dzOut = originXZ.y < unionBounds.min.z ? originXZ.y - unionBounds.min.z
                : (originXZ.y > unionBounds.max.z ? originXZ.y - unionBounds.max.z : 0f);

            Vector2 toOriginFromCenter = originXZ - centerXZ;
            Vector2 approachDir = (dxOut != 0f || dzOut != 0f)
                ? new Vector2(dxOut, dzOut).normalized
                : (toOriginFromCenter.sqrMagnitude > 1e-4f ? toOriginFromCenter.normalized : Vector2.down);

            // Project pickRay onto the wall-kick elevation plane so sliding the mouse across a tall building
            // maps smoothly along its alley-facing wall instead of sticking to the camera-facing South corner.
            Vector2 planeAimXZ = aimXZ;
            if (pickRay.HasValue && Mathf.Abs(pickRay.Value.direction.y) > 0.08f)
            {
                float planeY = groundAtCenter + estClingHeightU * s;
                float tPlane = (planeY - pickRay.Value.origin.y) / pickRay.Value.direction.y;
                if (tPlane > 0.1f && tPlane < 180f)
                {
                    var pHit = pickRay.Value.origin + pickRay.Value.direction * tPlane;
                    planeAimXZ = new Vector2(pHit.x, pHit.z);
                }
            }

            // Accept a direct 3D side-face ray hit ONLY when that face actually faces originSim and does not force
            // Nanaya to fly through the building's interior.
            bool pickFaceValid = hitPickRayOnSideFace
                && pickRaySideNormalXZ.sqrMagnitude > 0.5f
                && Vector2.Dot(pickRaySideNormalXZ, approachDir) >= 0.45f
                && !SegmentPassesThroughBuilding(originSim, aimSim, buildingId);

            Vector2 outDir;
            Vector2 chosenAnchorXZ;
            if (pickFaceValid)
            {
                outDir = pickRaySideNormalXZ;
                chosenAnchorXZ = aimXZ;
            }
            else
            {
                float absDx = Mathf.Abs(dxOut);
                float absDz = Mathf.Abs(dzOut);
                if (absDx > 1e-3f && absDz > 1e-3f && absDx <= absDz * 1.35f && absDz <= absDx * 1.35f)
                {
                    // True diagonal approach (~45 deg corner): both X and Z faces confront originSim cleanly,
                    // so let the player's cursor choose whichever of the two facing walls they aim closer to.
                    Vector2 xDir = new Vector2(Mathf.Sign(dxOut), 0f);
                    Vector2 zDir = new Vector2(0f, Mathf.Sign(dzOut));
                    float xFaceCoord = xDir.x > 0f ? unionBounds.max.x : unionBounds.min.x;
                    float zFaceCoord = zDir.y > 0f ? unionBounds.max.z : unionBounds.min.z;
                    float distToXFace = Mathf.Abs(planeAimXZ.x - xFaceCoord) / Mathf.Max(0.5f, unionBounds.extents.x);
                    float distToZFace = Mathf.Abs(planeAimXZ.y - zFaceCoord) / Mathf.Max(0.5f, unionBounds.extents.z);
                    outDir = distToXFace <= distToZFace ? xDir : zDir;
                }
                else if (absDx >= absDz && absDx > 1e-3f)
                {
                    outDir = new Vector2(Mathf.Sign(dxOut), 0f);
                }
                else if (absDz > 1e-3f)
                {
                    outDir = new Vector2(0f, Mathf.Sign(dzOut));
                }
                else
                {
                    // Origin sits inside unionBounds XZ envelope (e.g., recessed L-building alcove): snap via originEdgeXZ.
                    Vector2 rel = originEdgeXZ - centerXZ;
                    float nx = unionBounds.extents.x > 0.1f ? rel.x / unionBounds.extents.x : 0f;
                    float nz = unionBounds.extents.z > 0.1f ? rel.y / unionBounds.extents.z : 0f;
                    outDir = Mathf.Abs(nx) >= Mathf.Abs(nz)
                        ? new Vector2(nx >= 0f ? 1f : -1f, 0f)
                        : new Vector2(0f, nz >= 0f ? 1f : -1f);
                }

                // Slide smoothly along the chosen facing wall's tangent using the elevation-plane cursor hit,
                // keeping a clean inset from empty AABB corners and staying inside cast range of originSim.
                float insetX = Mathf.Min(0.85f, unionBounds.extents.x * 0.28f);
                float insetZ = Mathf.Min(0.85f, unionBounds.extents.z * 0.28f);
                float minX = unionBounds.min.x + insetX;
                float maxX = unionBounds.max.x - insetX;
                float minZ = unionBounds.min.z + insetZ;
                float maxZ = unionBounds.max.z - insetZ;
                if (minX > maxX) minX = maxX = unionBounds.center.x;
                if (minZ > maxZ) minZ = maxZ = unionBounds.center.z;

                Vector2 slideAnchor = Mathf.Abs(outDir.x) > 0.5f
                    ? new Vector2(outDir.x > 0f ? unionBounds.max.x : unionBounds.min.x, Mathf.Clamp(planeAimXZ.y, minZ, maxZ))
                    : new Vector2(Mathf.Clamp(planeAimXZ.x, minX, maxX), outDir.y > 0f ? unionBounds.max.z : unionBounds.min.z);

                var slideSim = new Num.Vector2(slideAnchor.x / s, slideAnchor.y / s);
                bool slideInRange = maxRange <= 0f
                    || Num.Vector2.DistanceSquared(originSim, slideSim) <= (maxRange + 140f) * (maxRange + 140f);
                chosenAnchorXZ = (slideInRange && !SegmentPassesThroughBuilding(originSim, slideSim, buildingId))
                    ? slideAnchor
                    : originEdgeXZ;
            }

            // Clamp anchor cleanly onto unionBounds and push to the exterior face along outDir.
            float marginX = Mathf.Abs(outDir.x) < 0.5f ? Mathf.Min(0.65f, unionBounds.extents.x * 0.25f) : 0f;
            float marginZ = Mathf.Abs(outDir.y) < 0.5f ? Mathf.Min(0.65f, unionBounds.extents.z * 0.25f) : 0f;
            Vector2 clampedOnBounds = new Vector2(
                Mathf.Clamp(chosenAnchorXZ.x, unionBounds.min.x + marginX, unionBounds.max.x - marginX),
                Mathf.Clamp(chosenAnchorXZ.y, unionBounds.min.z + marginZ, unionBounds.max.z - marginZ));

            // Push clampedOnBounds to the outer face of unionBounds along outDir so we start strictly outside overhangs.
            float exitDist = DistanceToAabbExitXZ(clampedOnBounds, outDir, unionBounds.min.x, unionBounds.max.x, unionBounds.min.z, unionBounds.max.z);
            Vector2 outerFaceXZ = clampedOnBounds + outDir * (exitDist + 0.05f);

            float safePullback = 0.60f;
            for (float pb = 0.60f; pb <= 2.80f; pb += 0.35f)
            {
                var probeXZ = outerFaceXZ + outDir * pb;
                var probeSim = new Num.Vector2(probeXZ.x / s, probeXZ.y / s);
                nav.CellOf(probeSim.X, probeSim.Y, out int pc, out int pr);
                int cellBId = nav.GetBuildingIdAtCell(pc, pr);
                if (cellBId >= 0 && cellBId != buildingId)
                    break;
                safePullback = pb;
            }

            Vector2 rayStartXZ = outerFaceXZ + outDir * safePullback;
            Vector2 inDir2D = -outDir;
            var inDir3D = new Vector3(inDir2D.x, 0f, inDir2D.y);
            var tangent2D = new Vector2(-outDir.y, outDir.x);

            float groundAtAnchor = SafeGroundHeightWorld(outerFaceXZ.x, outerFaceXZ.y, def);
            float clingHeightU = estClingHeightU;
            float feetY = groundAtAnchor + clingHeightU * s;

            // Long enough to traverse outer margin + deep inset facades (e.g. #13 zakkyo +183u inside Min.X).
            float diagXZ = Mathf.Sqrt(unionBounds.size.x * unionBounds.size.x + unionBounds.size.z * unionBounds.size.z);
            float maxRayMeters = safePullback + Mathf.Clamp(diagXZ * 0.75f, 3.5f, 11.0f);

            // 5 horizontal rays spanning boots, torso, head, and left/right shoulders so ANY protruding balcony
            // or pillar pushes the cling point 100% outside the facade!
            ReadOnlySpan<float> yOffsets = stackalloc float[5] { 0.78f, 0.14f, 1.42f, 0.78f, 0.78f };
            ReadOnlySpan<float> tOffsets = stackalloc float[5] { 0.00f, 0.00f, 0.00f, 0.34f, -0.34f };

            float outermostDist = float.PositiveInfinity;
            bool hitAny = false;
            Vector2 bestNormalXZ = default;
            float bestNormalDist = float.PositiveInfinity;

            for (int r = 0; r < 5; r++)
            {
                Vector2 start2 = rayStartXZ + tangent2D * tOffsets[r];
                var rayOrigin = new Vector3(start2.x, feetY + yOffsets[r], start2.y);
                if (!TryRayBuildingHorizontal(rayOrigin, inDir3D, maxRayMeters, zoneName, buildingId, unionBounds,
                    out var hit, out var hitN, out float dist))
                {
                    continue;
                }

                hitAny = true;
                if (dist < outermostDist)
                    outermostDist = dist;

                // Prefer clean vertical facade normals (reject horizontal balcony slab edges for orientation).
                if (Mathf.Abs(hitN.y) < 0.55f)
                {
                    var n2 = new Vector2(hitN.x, hitN.z);
                    if (n2.sqrMagnitude > 0.06f && dist < bestNormalDist)
                    {
                        n2.Normalize();
                        if (Vector2.Dot(n2, outDir) < 0f) n2 = -n2;
                        // Reject perpendicular balcony side-railings / mullions while preserving angled facades (45 deg -> 0.707).
                        if (Vector2.Dot(n2, outDir) > 0.50f)
                        {
                            bestNormalXZ = n2;
                            bestNormalDist = dist;
                        }
                    }
                }
            }

            Vector2 finalNormal2 = bestNormalXZ.sqrMagnitude > 0.5f ? bestNormalXZ : outDir;
            Vector2 surfaceXZ = hitAny
                ? rayStartXZ + inDir2D * outermostDist
                : outerFaceXZ;

            var surfaceSim = new Num.Vector2(surfaceXZ.x / s, surfaceXZ.y / s);
            var normalSim = new Num.Vector2(finalNormal2.x, finalNormal2.y);
            var posSim = surfaceSim + normalSim * WallStandOffUnits;

            float groundAtPos = SafeGroundHeightWorld(posSim.X * s, posSim.Y * s, def);
            float finalHeightU = Mathf.Max(150f, (feetY - groundAtPos) / s);

            sample = new BuildingSurfaceSample
            {
                BuildingId = buildingId,
                Pos = posSim,
                SurfacePos = surfaceSim,
                HeightUnits = finalHeightU,
                OutwardNormal = normalSim,
                IsWallCling = true,
                HitMesh = hitAny,
                RoofTopUnits = roofTopUnits,
            };
            return true;
        }

        bool SegmentPassesThroughBuilding(Num.Vector2 fromSim, Num.Vector2 toSim, int targetBuildingId)
        {
            if (nav == null || !nav.IsLoaded) return false;
            const int samples = 7;
            for (int k = 1; k < samples; k++)
            {
                // Skip the final ~15% right at the target facade (64u nav cell padding can touch the wall surface).
                float t = (k / (float)samples) * 0.85f;
                var pt = Num.Vector2.Lerp(fromSim, toSim, t);
                nav.CellOf(pt.X, pt.Y, out int c, out int r);
                if (nav.GetBuildingIdAtCell(c, r) == targetBuildingId)
                    return true;
            }
            return false;
        }

        float SafeGroundHeightWorld(float wx, float wz, MapBuildingDef def)
        {
            float gy = GroundHeightWorld(wx, wz);
            if (!float.IsFinite(gy) && def != null)
                gy = def.GroundZ * WorldScale.MetersPerUnit;
            return gy;
        }

        static float DistanceToAabbExitXZ(Vector2 pt, Vector2 dir, float minX, float maxX, float minZ, float maxZ)
        {
            float tExit = float.PositiveInfinity;
            if (Mathf.Abs(dir.x) > 1e-5f)
            {
                float tx = ((dir.x > 0f ? maxX : minX) - pt.x) / dir.x;
                if (tx >= 0f && tx < tExit) tExit = tx;
            }
            if (Mathf.Abs(dir.y) > 1e-5f)
            {
                float tz = ((dir.y > 0f ? maxZ : minZ) - pt.y) / dir.y;
                if (tz >= 0f && tz < tExit) tExit = tz;
            }
            return float.IsInfinity(tExit) ? 0f : Mathf.Max(0f, tExit);
        }

        struct BuildingTopDownFilter : ITriangleHitFilter
        {
            public float WorldX, WorldZ, RayOriginY, LocalDirLen, BestY;
            public Matrix4x4 L2W;
            public Vector3 WorldHit, WorldNormal;

            public bool Evaluate(float localT, Vector3 localN)
            {
                float wy = RayOriginY - (localT / LocalDirLen);
                if (wy <= BestY) return false;

                BestY = wy;
                WorldHit = new Vector3(WorldX, wy, WorldZ);
                Vector3 wn = L2W.MultiplyVector(localN);
                if (wn.y < 0f) wn = -wn;
                WorldNormal = wn.sqrMagnitude > 1e-6f ? wn.normalized : Vector3.up;
                return true;
            }
        }

        struct BuildingHorizontalFilter : ITriangleHitFilter
        {
            public MapWorld Owner;
            public Vector3 RayOrigin, RayDir;
            public float LocalDirLen, BestDist;
            public int TargetBuildingId;
            public float EnvMinX, EnvMaxX, EnvMinZ, EnvMaxZ;
            public Matrix4x4 L2W;
            public Vector3 WorldHit, WorldNormal;

            public bool Evaluate(float localT, Vector3 localN)
            {
                float worldT = localT / LocalDirLen;
                if (worldT <= 0.02f || worldT >= BestDist) return false;

                Vector3 wHit = RayOrigin + RayDir * worldT;
                if (!Owner.IsHorizontalHitForBuilding(wHit, TargetBuildingId, EnvMinX, EnvMaxX, EnvMinZ, EnvMaxZ))
                    return false;

                BestDist = worldT;
                WorldHit = wHit;
                Vector3 wn = L2W.MultiplyVector(localN);
                if (Vector3.Dot(wn, RayDir) > 0f) wn = -wn;
                WorldNormal = wn.sqrMagnitude > 1e-6f ? wn.normalized : -RayDir;
                return true;
            }
        }

        /// <summary>
        /// Dedicated top-down roof mesh raycast across <c>grappleObstacles</c> (including merged static chunks)
        /// without grapple's 0.45m horizontal distance filter or height cap.
        /// </summary>
        bool TryRayBuildingTopDown(float worldX, float worldZ, string zoneName, float minY, out Vector3 worldHit, out Vector3 worldNormal)
        {
            worldHit = default;
            worldNormal = Vector3.up;
            EnsureGrappleObstacles();
            if (grappleObstacles.Count == 0) return false;

            float bestY = minY;
            bool hitAny = false;

            for (int i = 0; i < grappleObstacles.Count; i++)
            {
                var e = grappleObstacles[i];
                if (!IsBuildingObstacle(e, zoneName))
                    continue;

                var wb = e.WorldBounds;
                if (wb.max.y <= bestY || worldX < wb.min.x || worldX > wb.max.x || worldZ < wb.min.z || worldZ > wb.max.z)
                    continue;

                float rayOriginY = wb.max.y + 1.0f;
                if (!TryPrepareLocalRay(e, new Vector3(worldX, rayOriginY, worldZ), Vector3.down, out var l2w, out var localOrigin, out var localDirNorm, out float localDirLen, out float tEnter, out float tExit))
                    continue;

                float maxWorldT = rayOriginY - bestY;
                if (tEnter / localDirLen >= maxWorldT) continue;

                if (e.Mesh.isReadable)
                {
                    float tMaxLocal = MathF.Min(tExit, maxWorldT * localDirLen);
                    var filter = new BuildingTopDownFilter
                    {
                        WorldX = worldX,
                        WorldZ = worldZ,
                        RayOriginY = rayOriginY,
                        LocalDirLen = localDirLen,
                        BestY = bestY,
                        L2W = l2w,
                        WorldHit = worldHit,
                        WorldNormal = worldNormal,
                    };
                    if (RaycastMeshTriangles(e, localOrigin, localDirNorm, tEnter, tMaxLocal, ref filter))
                    {
                        bestY = filter.BestY;
                        worldHit = filter.WorldHit;
                        worldNormal = filter.WorldNormal;
                        hitAny = true;
                    }
                }
                else
                {
                    float wy = rayOriginY - MathF.Max(0.01f, tEnter / localDirLen);
                    if (wy > bestY)
                    {
                        bestY = wy;
                        worldHit = new Vector3(worldX, wy, worldZ);
                        worldNormal = Vector3.up;
                        hitAny = true;
                    }
                }
            }

            return hitAny;
        }

        /// <summary>
        /// Dedicated horizontal exterior wall raycast across <c>grappleObstacles</c> (no 0.45m min-distance trap),
        /// filtering hits to <paramref name="targetBuildingId"/>'s envelope so neighboring buildings across narrow alleys are ignored.
        /// </summary>
        bool TryRayBuildingHorizontal(
            Vector3 rayOrigin,
            Vector3 rayDir,
            float maxDistMeters,
            string zoneName,
            int targetBuildingId,
            Bounds unionBounds,
            out Vector3 worldHit,
            out Vector3 worldNormal,
            out float bestDist)
        {
            worldHit = default;
            worldNormal = -rayDir;
            bestDist = maxDistMeters;
            EnsureGrappleObstacles();
            if (grappleObstacles.Count == 0) return false;

            var ray = new Ray(rayOrigin, rayDir);
            bool hitAny = false;
            float envMinX = unionBounds.min.x - 1.65f;
            float envMaxX = unionBounds.max.x + 1.65f;
            float envMinZ = unionBounds.min.z - 1.65f;
            float envMaxZ = unionBounds.max.z + 1.65f;

            for (int i = 0; i < grappleObstacles.Count; i++)
            {
                var e = grappleObstacles[i];
                if (!IsBuildingObstacle(e, zoneName))
                    continue;

                var wb = e.WorldBounds;
                if (rayOrigin.y < wb.min.y - 0.05f || rayOrigin.y > wb.max.y + 0.05f)
                    continue;
                if (!wb.IntersectRay(ray, out float bDist) || bDist > bestDist)
                    continue;

                if (!TryPrepareLocalRay(e, rayOrigin, rayDir, out var l2w, out var localOrigin, out var localDirNorm, out float localDirLen, out float tEnter, out float tExit))
                    continue;
                if (tEnter / localDirLen >= bestDist) continue;

                if (e.Mesh.isReadable)
                {
                    float tMaxLocal = MathF.Min(tExit, bestDist * localDirLen);
                    var filter = new BuildingHorizontalFilter
                    {
                        Owner = this,
                        RayOrigin = rayOrigin,
                        RayDir = rayDir,
                        LocalDirLen = localDirLen,
                        BestDist = bestDist,
                        TargetBuildingId = targetBuildingId,
                        EnvMinX = envMinX,
                        EnvMaxX = envMaxX,
                        EnvMinZ = envMinZ,
                        EnvMaxZ = envMaxZ,
                        L2W = l2w,
                        WorldHit = worldHit,
                        WorldNormal = worldNormal,
                    };
                    if (RaycastMeshTriangles(e, localOrigin, localDirNorm, tEnter, tMaxLocal, ref filter))
                    {
                        bestDist = filter.BestDist;
                        worldHit = filter.WorldHit;
                        worldNormal = filter.WorldNormal;
                        hitAny = true;
                    }
                }
                else
                {
                    float worldT = MathF.Max(0.02f, tEnter / localDirLen);
                    if (worldT < bestDist)
                    {
                        Vector3 wHit = rayOrigin + rayDir * worldT;
                        if (IsHorizontalHitForBuilding(wHit, targetBuildingId, envMinX, envMaxX, envMinZ, envMaxZ))
                        {
                            bestDist = worldT;
                            worldHit = wHit;
                            worldNormal = -rayDir;
                            hitAny = true;
                        }
                    }
                }
            }

            return hitAny;
        }

        bool IsBuildingObstacle(GrappleObstacleEntry e, string zoneName)
        {
            if (e == null || e.Renderer == null || e.Mesh == null || e.Zone != zoneName)
                return false;
            if (!e.Renderer.enabled || !e.Renderer.gameObject.activeSelf)
                return false;
            var tr = e.Renderer.transform;
            if (trees != null && tr.IsChildOf(trees)) return false;
            if (streetLamps != null && tr.IsChildOf(streetLamps)) return false;
            string n = e.Renderer.gameObject.name;
            if (n.IndexOf("lamp", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("tree", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("bush", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("pole", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("hydrant", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("bench", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return true;
        }

        bool IsHorizontalHitForBuilding(Vector3 wHit, int targetBuildingId, float envMinX, float envMaxX, float envMinZ, float envMaxZ)
        {
            if (wHit.x < envMinX || wHit.x > envMaxX || wHit.z < envMinZ || wHit.z > envMaxZ)
                return false;
            if (nav != null && nav.IsLoaded)
            {
                var sim = WorldScale.ToSim(wHit);
                nav.CellOf(sim.X, sim.Y, out int c, out int r);
                int hitBId = nav.GetBuildingIdAtCell(c, r);
                if (hitBId >= 0 && hitBId != targetBuildingId)
                    return false;
            }
            return true;
        }
    }
}
