using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class MapWorld
    {
        const int ObstacleGridDim = 8;
        const int ObstacleGridThresholdTris = 128;

        sealed class GrappleObstacleEntry
        {
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public string Zone;
            public Bounds WorldBounds;
            public Bounds LocalBounds;
            public Vector3[] Verts;
            public int[] Tris;
            public bool MeshDataCached;
            // Optional 8x8 local-XZ spatial grid for large merged chunks (*_OptChunks).
            public bool HasGrid;
            public float GridMinX, GridMinZ, GridInvCellX, GridInvCellZ;
            public int[] CellOffsets; // length = ObstacleGridDim * ObstacleGridDim + 1
            public int[] CellTris;    // triangle start indices (multiples of 3)
        }

        struct ObstacleCandidate
        {
            public GrappleObstacleEntry Entry;
            public float BoundsDist;
        }

        static readonly Vector2[] SnapOffsets =
        {
            new Vector2(0f, 0.014f),
            new Vector2(0f, -0.014f),
            new Vector2(0.014f, 0f),
            new Vector2(-0.014f, 0f),
        };

        readonly List<GrappleObstacleEntry> grappleObstacles = new List<GrappleObstacleEntry>(256);
        readonly List<GrappleObstacleEntry> groundSurfaceMeshes = new List<GrappleObstacleEntry>(256);
        readonly List<ObstacleCandidate> obstacleCandidates = new List<ObstacleCandidate>(32);
        readonly Dictionary<long, float> visualGroundCache = new Dictionary<long, float>(1024);
        string visualGroundCacheZone;
        bool grappleObstaclesBuilt;
        bool groundSurfacesBuilt;
        int rayStampCounter;
        int[] triStampScratch = Array.Empty<int>();

        void ClearGrappleObstacles()
        {
            grappleObstacles.Clear();
            groundSurfaceMeshes.Clear();
            obstacleCandidates.Clear();
            visualGroundCache.Clear();
            visualGroundCacheZone = null;
            grappleObstaclesBuilt = false;
            groundSurfacesBuilt = false;
        }

        void EnsureGrappleObstacles()
        {
            if (grappleObstaclesBuilt) return;
            grappleObstaclesBuilt = true;
            grappleObstacles.Clear();
            if (arenaBase != null) CollectGrappleObstaclesUnder(arenaBase, ArenaZone, forceIncludeAll: false, requireExplicitObstacle: false);
            if (cityDress != null) CollectGrappleObstaclesUnder(cityDress, ArenaZone, forceIncludeAll: false, requireExplicitObstacle: false);
            if (trees != null) CollectGrappleObstaclesUnder(trees, ArenaZone, forceIncludeAll: true, requireExplicitObstacle: false);
            if (streetLamps != null) CollectGrappleObstaclesUnder(streetLamps, ArenaZone, forceIncludeAll: true, requireExplicitObstacle: false);
            if (outskirtsPort != null) CollectGrappleObstaclesUnder(outskirtsPort, ArenaZone, forceIncludeAll: false, requireExplicitObstacle: false);
            if (river != null) CollectGrappleObstaclesUnder(river, ArenaZone, forceIncludeAll: false, requireExplicitObstacle: false);
            if (relief != null) CollectGrappleObstaclesUnder(relief, ArenaZone, forceIncludeAll: false, requireExplicitObstacle: true);
            foreach (var kv in extraZones)
            {
                if (kv.Value != null) CollectGrappleObstaclesUnder(kv.Value, kv.Key, forceIncludeAll: false, requireExplicitObstacle: false);
            }
        }

        static bool IsLeafOrFoliageRenderer(MeshRenderer mr)
        {
            string n = mr.gameObject.name;
            if (n.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("leaves", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("foliage", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            var mats = mr.sharedMaterials;
            if (mats != null)
            {
                for (int i = 0; i < mats.Length; i++)
                {
                    var sh = mats[i] != null ? mats[i].shader : null;
                    if (sh != null && sh.name == "Fbt/Map/FuyukiLeaf") return true;
                }
            }
            return false;
        }

        static bool IsExcludedGroundOrDecorName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string n = name.ToLowerInvariant();
            if (n.Contains("shadowproxy") || n.Contains("shadow_proxy")) return true;
            if (n.StartsWith("m_mod_", StringComparison.Ordinal) || n.StartsWith("m_ubw_", StringComparison.Ordinal)) return true;
            if (n.Contains("decal") || n.Contains("puddle") || n.Contains("water") || n.Contains("river_surface")) return true;
            if (n.Contains("road") || n.Contains("ground") || n.Contains("terrain") || n.Contains("sidewalk") || n.Contains("plaza")) return true;
            if (n.Contains("weeds") || n.Contains("petals") || n.Contains("leaves") || n.Contains("leaf") || n.Contains("grass") || n.Contains("steps_") || n.Contains("stairs")) return true;
            if (n.StartsWith("o_ubw_gear", StringComparison.Ordinal)) return true;
            return false;
        }

        void CollectGrappleObstaclesUnder(Transform root, string zoneName, bool forceIncludeAll, bool requireExplicitObstacle)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeSelf) continue;
                if (mr.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                // Never raycast tens of thousands of alpha-cutout tree leaf cards; tree trunks remain grappleable.
                if (IsLeafOrFoliageRenderer(mr)) continue;

                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                var wb = mr.bounds;
                if (wb.size.sqrMagnitude < 1e-4f)
                    wb = TransformMeshBounds(mr.transform.localToWorldMatrix, mf.sharedMesh.bounds);
                if (wb.size.sqrMagnitude < 1e-4f) continue;

                var role = mr.GetComponent<MapSurfaceRole>();
                if (role != null)
                {
                    if (role.Role == MapSurfaceKind.Ignored || role.Role == MapSurfaceKind.WalkableGround) continue;
                    if (requireExplicitObstacle && role.Role != MapSurfaceKind.Obstacle && !role.IsOccluder) continue;
                    if (role.Role != MapSurfaceKind.Obstacle && !role.IsOccluder && !forceIncludeAll && IsExcludedGroundOrDecorName(mr.gameObject.name))
                        continue;
                }
                else
                {
                    if (requireExplicitObstacle) continue;
                    if (!forceIncludeAll)
                    {
                        if (IsExcludedGroundOrDecorName(mr.gameObject.name)) continue;
                        if (wb.size.y < 0.40f) continue;
                    }
                }

                grappleObstacles.Add(new GrappleObstacleEntry
                {
                    Renderer = mr,
                    Mesh = mf.sharedMesh,
                    Zone = zoneName,
                    WorldBounds = wb,
                    LocalBounds = mf.sharedMesh.bounds,
                });
            }
        }

        static void BuildMeshSpatialGrid(GrappleObstacleEntry e)
        {
            e.MeshDataCached = true;
            e.Verts = e.Mesh.vertices;
            e.Tris = e.Mesh.triangles;
            if (e.Verts == null || e.Tris == null) return;
            int triCount = e.Tris.Length / 3;
            if (triCount <= ObstacleGridThresholdTris) return;

            var lb = e.LocalBounds;
            float sizeX = MathF.Max(0.01f, lb.size.x);
            float sizeZ = MathF.Max(0.01f, lb.size.z);
            float minX = lb.min.x;
            float minZ = lb.min.z;
            float invX = ObstacleGridDim / sizeX;
            float invZ = ObstacleGridDim / sizeZ;
            const int cellCount = ObstacleGridDim * ObstacleGridDim;

            var counts = new int[cellCount];
            var verts = e.Verts;
            var tris = e.Tris;
            int totalRefs = 0;

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                var v0 = verts[tris[t]];
                var v1 = verts[tris[t + 1]];
                var v2 = verts[tris[t + 2]];
                float x0 = MathF.Min(v0.x, MathF.Min(v1.x, v2.x));
                float x1 = MathF.Max(v0.x, MathF.Max(v1.x, v2.x));
                float z0 = MathF.Min(v0.z, MathF.Min(v1.z, v2.z));
                float z1 = MathF.Max(v0.z, MathF.Max(v1.z, v2.z));

                int cx0 = Math.Clamp((int)((x0 - minX) * invX), 0, ObstacleGridDim - 1);
                int cx1 = Math.Clamp((int)((x1 - minX) * invX), 0, ObstacleGridDim - 1);
                int cz0 = Math.Clamp((int)((z0 - minZ) * invZ), 0, ObstacleGridDim - 1);
                int cz1 = Math.Clamp((int)((z1 - minZ) * invZ), 0, ObstacleGridDim - 1);

                for (int cz = cz0; cz <= cz1; cz++)
                {
                    int row = cz * ObstacleGridDim;
                    for (int cx = cx0; cx <= cx1; cx++)
                    {
                        counts[row + cx]++;
                        totalRefs++;
                    }
                }
            }

            var offsets = new int[cellCount + 1];
            int acc = 0;
            for (int i = 0; i < cellCount; i++)
            {
                offsets[i] = acc;
                acc += counts[i];
            }
            offsets[cellCount] = acc;

            var cellTris = new int[totalRefs];
            var cursor = new int[cellCount];
            Array.Copy(offsets, cursor, cellCount);

            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                var v0 = verts[tris[t]];
                var v1 = verts[tris[t + 1]];
                var v2 = verts[tris[t + 2]];
                float x0 = MathF.Min(v0.x, MathF.Min(v1.x, v2.x));
                float x1 = MathF.Max(v0.x, MathF.Max(v1.x, v2.x));
                float z0 = MathF.Min(v0.z, MathF.Min(v1.z, v2.z));
                float z1 = MathF.Max(v0.z, MathF.Max(v1.z, v2.z));

                int cx0 = Math.Clamp((int)((x0 - minX) * invX), 0, ObstacleGridDim - 1);
                int cx1 = Math.Clamp((int)((x1 - minX) * invX), 0, ObstacleGridDim - 1);
                int cz0 = Math.Clamp((int)((z0 - minZ) * invZ), 0, ObstacleGridDim - 1);
                int cz1 = Math.Clamp((int)((z1 - minZ) * invZ), 0, ObstacleGridDim - 1);

                for (int cz = cz0; cz <= cz1; cz++)
                {
                    int row = cz * ObstacleGridDim;
                    for (int cx = cx0; cx <= cx1; cx++)
                        cellTris[cursor[row + cx]++] = t;
                }
            }

            e.HasGrid = true;
            e.GridMinX = minX;
            e.GridMinZ = minZ;
            e.GridInvCellX = invX;
            e.GridInvCellZ = invZ;
            e.CellOffsets = offsets;
            e.CellTris = cellTris;
        }

        /// <summary>
        /// Exact 3D obstacle raycast (including rooftops, roof peaks, walls, lamps, and tree trunks) with a subtle
        /// angular snap fallback for thin lampposts and roof eaves. Call on discrete clicks, not every idle frame.
        /// </summary>
        public bool TryRayObstacleWithSnap(Ray ray, Vector3 casterWorld, float maxRangeMeters, out Vector3 worldHit, out Vector3 worldNormal)
        {
            if (TryRayObstacle(ray, casterWorld, maxRangeMeters, out worldHit, out worldNormal))
                return true;

            Vector3 dir = ray.direction.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();
            Vector3 up = Vector3.Cross(dir, right).normalized;

            float bestDist = float.PositiveInfinity;
            bool found = false;
            worldHit = default;
            worldNormal = Vector3.up;
            for (int i = 0; i < SnapOffsets.Length; i++)
            {
                var off = SnapOffsets[i];
                var jitterRay = new Ray(ray.origin, (dir + right * off.x + up * off.y).normalized);
                if (TryRayObstacle(jitterRay, casterWorld, maxRangeMeters, out var hit, out var n))
                {
                    float d = (hit - ray.origin).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        worldHit = hit;
                        worldNormal = n;
                        found = true;
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// Searches for the highest valid 3D obstacle surface at the click location (preferring rooftops, roof ridges,
        /// and lamp tops over lower walls or street level beside them).
        /// </summary>
        internal bool TryFindHighestObstacleAtClick(
            Ray ray, Vector3 clickGroundWorld, Vector3 casterWorld, float maxRangeMeters, bool useSnap,
            out Vector3 worldHit, out Vector3 worldNormal)
        {
            worldHit = default;
            worldNormal = Vector3.up;
            EnsureGrappleObstacles();
            if (grappleObstacles.Count == 0) return false;

            float rangeLimit = maxRangeMeters + 0.65f;
            float rangeLimitSq = rangeLimit * rangeLimit;

            Vector3 directHit = default;
            Vector3 directNormal = Vector3.up;
            bool hasDirect = useSnap
                ? TryRayObstacleWithSnap(ray, casterWorld, maxRangeMeters, out directHit, out directNormal)
                : TryRayObstacle(ray, casterWorld, maxRangeMeters, out directHit, out directNormal);

            float bestY = hasDirect ? directHit.y : float.NegativeInfinity;
            Vector3 bestHit = directHit;
            Vector3 bestNormal = hasDirect ? directNormal : Vector3.up;
            bool found = hasDirect;

            const float innerR = 0.85f;
            if (hasDirect)
            {
                if (TryRayObstacleVertical(directHit.x, directHit.z, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal))
                    found = true;

                float hnX = directNormal.x, hnZ = directNormal.z;
                float hnSq = hnX * hnX + hnZ * hnZ;
                if (hnSq > 0.04f)
                {
                    float invHn = 1f / MathF.Sqrt(hnSq);
                    if (TryRayObstacleVertical(directHit.x - hnX * invHn * 0.45f, directHit.z - hnZ * invHn * 0.45f,
                        casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal))
                        found = true;
                }

                if (TryRayObstacleVertical(directHit.x + innerR, directHit.z, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(directHit.x - innerR, directHit.z, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(directHit.x, directHit.z + innerR, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(directHit.x, directHit.z - innerR, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
            }
            else
            {
                float cx = clickGroundWorld.x, cz = clickGroundWorld.z;
                if (TryRayObstacleVertical(cx, cz, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx + innerR, cz, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx - innerR, cz, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx, cz + innerR, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx, cz - innerR, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;

                float diag = (useSnap ? 1.75f : 1.25f) * 0.70710678f;
                if (TryRayObstacleVertical(cx + diag, cz + diag, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx - diag, cz + diag, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx + diag, cz - diag, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
                if (TryRayObstacleVertical(cx - diag, cz - diag, casterWorld, rangeLimitSq, ref bestY, ref bestHit, ref bestNormal)) found = true;
            }

            if (!found) return false;
            worldHit = bestHit;
            worldNormal = bestNormal;
            return true;
        }

        bool TryRayObstacleVertical(
            float worldX, float worldZ, Vector3 casterWorld, float rangeLimitSq,
            ref float bestY, ref Vector3 bestHit, ref Vector3 bestNormal)
        {
            float hdx = worldX - casterWorld.x, hdz = worldZ - casterWorld.z;
            float horizSq = hdx * hdx + hdz * hdz;
            if (horizSq > rangeLimitSq || horizSq < 0.45f * 0.45f) return false;

            string activeZone = string.IsNullOrEmpty(shownZone) ? ArenaZone : shownZone;
            // Require a small vertical gain over an existing hit so flat-roof float jitter keeps the cursor's exact XZ.
            float colBestY = float.IsNegativeInfinity(bestY) ? float.NegativeInfinity : bestY + 0.02f;
            bool hitAny = false;

            for (int i = 0; i < grappleObstacles.Count; i++)
            {
                var e = grappleObstacles[i];
                if (e.Renderer == null || e.Mesh == null || e.Zone != activeZone || !e.Renderer.enabled || !e.Renderer.gameObject.activeInHierarchy)
                    continue;

                var wb = e.WorldBounds;
                if (wb.max.y <= colBestY || worldX < wb.min.x || worldX > wb.max.x || worldZ < wb.min.z || worldZ > wb.max.z)
                    continue;

                float rayOriginY = wb.max.y + 1.0f;
                var ray = new Ray(new Vector3(worldX, rayOriginY, worldZ), Vector3.down);
                var tr = e.Renderer.transform;
                var w2l = tr.worldToLocalMatrix;
                var l2w = tr.localToWorldMatrix;

                Vector3 localOrigin = w2l.MultiplyPoint3x4(ray.origin);
                Vector3 localDir = w2l.MultiplyVector(ray.direction);
                float localDirLen = localDir.magnitude;
                if (localDirLen < 1e-6f) continue;
                Vector3 localDirNorm = localDir / localDirLen;

                if (!TryClipRayToAabb(localOrigin, localDirNorm, e.LocalBounds.min, e.LocalBounds.max, out float tEnterLocal, out float tExitLocal))
                    continue;

                float localBestT = float.IsNegativeInfinity(colBestY) ? float.PositiveInfinity : MathF.Max(0.01f, rayOriginY - colBestY);
                float worldBoundsT = tEnterLocal / localDirLen;
                if (worldBoundsT >= localBestT) continue;

                if (e.Mesh.isReadable)
                {
                    if (!e.MeshDataCached) BuildMeshSpatialGrid(e);
                    var verts = e.Verts;
                    var tris = e.Tris;
                    if (verts == null || tris == null || tris.Length < 3) continue;

                    if (e.HasGrid)
                    {
                        float tMaxLocal = MathF.Min(tExitLocal, localBestT * localDirLen);
                        Vector3 candHit = default;
                        Vector3 candNormal = Vector3.up;
                        if (RaycastGridTriangles(e, ray, localOrigin, localDirNorm, localDirLen, tEnterLocal, tMaxLocal,
                            l2w, casterWorld, rangeLimitSq, ref localBestT, ref candHit, ref candNormal)
                            && candHit.y > colBestY)
                        {
                            colBestY = bestY = candHit.y;
                            bestHit = candHit;
                            bestNormal = candNormal.y < 0f ? -candNormal : candNormal;
                            hitAny = true;
                        }
                    }
                    else
                    {
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            var v0 = verts[tris[t]];
                            var v1 = verts[tris[t + 1]];
                            var v2 = verts[tris[t + 2]];
                            if (!IntersectRayTriangle(localOrigin, localDirNorm, v0, v1, v2, out float localT, out var localN))
                                continue;
                            float worldT = localT / localDirLen;
                            if (worldT <= 0.01f || worldT >= localBestT) continue;

                            Vector3 wHit = ray.origin + ray.direction * worldT;
                            if (wHit.y <= colBestY || !IsValidObstacleHit(wHit, casterWorld, rangeLimitSq)) continue;

                            localBestT = worldT;
                            colBestY = bestY = wHit.y;
                            bestHit = wHit;
                            Vector3 wn = l2w.MultiplyVector(localN);
                            if (wn.y < 0f) wn = -wn;
                            bestNormal = wn.sqrMagnitude > 1e-6f ? wn.normalized : Vector3.up;
                            hitAny = true;
                        }
                    }
                }
                else
                {
                    float worldT = MathF.Max(0.01f, worldBoundsT);
                    if (worldT < localBestT)
                    {
                        Vector3 wHit = ray.origin + ray.direction * worldT;
                        if (wHit.y > colBestY && IsValidObstacleHit(wHit, casterWorld, rangeLimitSq))
                        {
                            colBestY = bestY = wHit.y;
                            bestHit = wHit;
                            bestNormal = Vector3.up;
                            hitAny = true;
                        }
                    }
                }
            }

            return hitAny;
        }

        /// <summary>
        /// Casts <paramref name="ray"/> against active zone obstacle meshes (rooftops, walls, trees, streetlamps, props),
        /// returning the nearest valid 3D surface hit within <paramref name="maxRangeMeters"/> of <paramref name="casterWorld"/>.
        /// </summary>
        public bool TryRayObstacle(Ray ray, Vector3 casterWorld, float maxRangeMeters, out Vector3 worldHit, out Vector3 worldNormal)
        {
            worldHit = default;
            worldNormal = Vector3.up;
            EnsureGrappleObstacles();
            if (grappleObstacles.Count == 0) return false;

            string activeZone = string.IsNullOrEmpty(shownZone) ? ArenaZone : shownZone;
            float rangeLimit = maxRangeMeters + 0.65f;
            float rangeLimitSq = rangeLimit * rangeLimit;
            float broadLimit = rangeLimit + 2.5f;
            float broadLimitSq = broadLimit * broadLimit;

            obstacleCandidates.Clear();
            for (int i = 0; i < grappleObstacles.Count; i++)
            {
                var e = grappleObstacles[i];
                if (e.Renderer == null || e.Mesh == null || e.Zone != activeZone || !e.Renderer.enabled || !e.Renderer.gameObject.activeInHierarchy)
                    continue;
                var closest = e.WorldBounds.ClosestPoint(casterWorld);
                float dx = closest.x - casterWorld.x, dz = closest.z - casterWorld.z;
                if (dx * dx + dz * dz > broadLimitSq) continue;
                if (e.WorldBounds.IntersectRay(ray, out float bDist) && bDist >= -0.5f)
                    obstacleCandidates.Add(new ObstacleCandidate { Entry = e, BoundsDist = MathF.Max(0f, bDist) });
            }

            if (obstacleCandidates.Count == 0) return false;
            obstacleCandidates.Sort((a, b) => a.BoundsDist.CompareTo(b.BoundsDist));

            float bestT = float.PositiveInfinity;
            bool hitAny = false;

            for (int c = 0; c < obstacleCandidates.Count; c++)
            {
                var cand = obstacleCandidates[c];
                if (cand.BoundsDist > bestT) break;

                var e = cand.Entry;
                var tr = e.Renderer.transform;
                var w2l = tr.worldToLocalMatrix;
                var l2w = tr.localToWorldMatrix;

                Vector3 localOrigin = w2l.MultiplyPoint3x4(ray.origin);
                Vector3 localDir = w2l.MultiplyVector(ray.direction);
                float localDirLen = localDir.magnitude;
                if (localDirLen < 1e-6f) continue;
                Vector3 localDirNorm = localDir / localDirLen;

                if (!TryClipRayToAabb(localOrigin, localDirNorm, e.LocalBounds.min, e.LocalBounds.max, out float tEnterLocal, out float tExitLocal))
                    continue;
                float worldBoundsT = tEnterLocal / localDirLen;
                if (worldBoundsT > bestT) continue;

                if (e.Mesh.isReadable)
                {
                    if (!e.MeshDataCached) BuildMeshSpatialGrid(e);
                    var verts = e.Verts;
                    var tris = e.Tris;
                    if (verts == null || tris == null || tris.Length < 3) continue;

                    if (e.HasGrid)
                    {
                        float tMaxLocal = MathF.Min(tExitLocal, bestT * localDirLen);
                        if (RaycastGridTriangles(e, ray, localOrigin, localDirNorm, localDirLen, tEnterLocal, tMaxLocal,
                            l2w, casterWorld, rangeLimitSq, ref bestT, ref worldHit, ref worldNormal))
                            hitAny = true;
                    }
                    else
                    {
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            var v0 = verts[tris[t]];
                            var v1 = verts[tris[t + 1]];
                            var v2 = verts[tris[t + 2]];
                            if (!IntersectRayTriangle(localOrigin, localDirNorm, v0, v1, v2, out float localT, out var localN))
                                continue;
                            float worldT = localT / localDirLen;
                            if (worldT <= 0.01f || worldT >= bestT) continue;

                            Vector3 wHit = ray.origin + ray.direction * worldT;
                            if (!IsValidObstacleHit(wHit, casterWorld, rangeLimitSq)) continue;

                            bestT = worldT;
                            worldHit = wHit;
                            Vector3 wn = l2w.MultiplyVector(localN);
                            worldNormal = wn.sqrMagnitude > 1e-6f ? wn.normalized : Vector3.up;
                            hitAny = true;
                        }
                    }
                }
                else
                {
                    float worldT = MathF.Max(0.01f, worldBoundsT);
                    if (worldT < bestT)
                    {
                        Vector3 wHit = ray.origin + ray.direction * worldT;
                        if (IsValidObstacleHit(wHit, casterWorld, rangeLimitSq))
                        {
                            bestT = worldT;
                            worldHit = wHit;
                            worldNormal = Vector3.up;
                            hitAny = true;
                        }
                    }
                }
            }

            return hitAny;
        }

        bool RaycastGridTriangles(
            GrappleObstacleEntry e,
            Ray worldRay,
            Vector3 localOrigin,
            Vector3 localDir,
            float localDirLen,
            float tEnter,
            float tExit,
            Matrix4x4 l2w,
            Vector3 casterWorld,
            float rangeLimitSq,
            ref float bestT,
            ref Vector3 worldHit,
            ref Vector3 worldNormal)
        {
            if (tExit < tEnter) return false;
            var verts = e.Verts;
            var tris = e.Tris;
            int triCount = tris.Length / 3;
            if (triStampScratch.Length < triCount)
                triStampScratch = new int[Math.Max(triCount, triStampScratch.Length * 2)];
            int stamp = ++rayStampCounter;
            if (stamp == int.MaxValue)
            {
                Array.Clear(triStampScratch, 0, triStampScratch.Length);
                stamp = rayStampCounter = 1;
            }

            Vector3 p0 = localOrigin + localDir * tEnter;
            Vector3 p1 = localOrigin + localDir * tExit;
            int cx0 = Math.Clamp((int)((MathF.Min(p0.x, p1.x) - e.GridMinX) * e.GridInvCellX), 0, ObstacleGridDim - 1);
            int cx1 = Math.Clamp((int)((MathF.Max(p0.x, p1.x) - e.GridMinX) * e.GridInvCellX), 0, ObstacleGridDim - 1);
            int cz0 = Math.Clamp((int)((MathF.Min(p0.z, p1.z) - e.GridMinZ) * e.GridInvCellZ), 0, ObstacleGridDim - 1);
            int cz1 = Math.Clamp((int)((MathF.Max(p0.z, p1.z) - e.GridMinZ) * e.GridInvCellZ), 0, ObstacleGridDim - 1);

            bool hitAny = false;
            var offsets = e.CellOffsets;
            var cellTris = e.CellTris;

            for (int cz = cz0; cz <= cz1; cz++)
            {
                int row = cz * ObstacleGridDim;
                for (int cx = cx0; cx <= cx1; cx++)
                {
                    int cellIdx = row + cx;
                    int start = offsets[cellIdx];
                    int end = offsets[cellIdx + 1];
                    for (int k = start; k < end; k++)
                    {
                        int t = cellTris[k];
                        int triIdx = t / 3;
                        if (triStampScratch[triIdx] == stamp) continue;
                        triStampScratch[triIdx] = stamp;

                        var v0 = verts[tris[t]];
                        var v1 = verts[tris[t + 1]];
                        var v2 = verts[tris[t + 2]];
                        if (!IntersectRayTriangle(localOrigin, localDir, v0, v1, v2, out float localT, out var localN))
                            continue;
                        float worldT = localT / localDirLen;
                        if (worldT <= 0.01f || worldT >= bestT) continue;

                        Vector3 wHit = worldRay.origin + worldRay.direction * worldT;
                        if (!IsValidObstacleHit(wHit, casterWorld, rangeLimitSq)) continue;

                        bestT = worldT;
                        worldHit = wHit;
                        Vector3 wn = l2w.MultiplyVector(localN);
                        worldNormal = wn.sqrMagnitude > 1e-6f ? wn.normalized : Vector3.up;
                        hitAny = true;
                    }
                }
            }
            return hitAny;
        }

        static bool TryClipRayToAabb(Vector3 orig, Vector3 dir, Vector3 min, Vector3 max, out float tMin, out float tMax)
        {
            tMin = 0f;
            tMax = float.PositiveInfinity;
            if (!ClipSlab(orig.x, dir.x, min.x, max.x, ref tMin, ref tMax)) return false;
            if (!ClipSlab(orig.y, dir.y, min.y, max.y, ref tMin, ref tMax)) return false;
            if (!ClipSlab(orig.z, dir.z, min.z, max.z, ref tMin, ref tMax)) return false;
            return tMax >= tMin && tMax >= 0f;

            static bool ClipSlab(float o, float d, float lo, float hi, ref float t0, ref float t1)
            {
                if (MathF.Abs(d) < 1e-7f) return o >= lo && o <= hi;
                float inv = 1f / d;
                float a = (lo - o) * inv;
                float b = (hi - o) * inv;
                if (a > b) (a, b) = (b, a);
                if (a > t0) t0 = a;
                if (b < t1) t1 = b;
                return t0 <= t1;
            }
        }

        bool IsValidObstacleHit(Vector3 wHit, Vector3 casterWorld, float rangeLimitSq)
        {
            float dx = wHit.x - casterWorld.x, dz = wHit.z - casterWorld.z;
            float horizSq = dx * dx + dz * dz;
            if (horizSq > rangeLimitSq || horizSq < 0.45f * 0.45f) return false;

            float groundY = GroundHeightWorld(wHit.x, wHit.z);
            if (wHit.y >= groundY + 0.30f) return true;
            if (nav.IsLoaded)
            {
                var sim = WorldScale.ToSim(wHit);
                return !nav.IsWalkablePoint(sim.X, sim.Y);
            }
            return false;
        }

        static bool IsVisualGroundSurfaceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (n.Contains("shadow") || n.Contains("proxy") || n.Contains("water") || n.Contains("puddle")
                || n.Contains("vapor") || n.Contains("petal") || n.Contains("lily") || n.Contains("flower")
                || n.Contains("bush") || n.Contains("fern") || n.Contains("weed") || n.Contains("leaf")
                || n.Contains("leaves") || n.Contains("foliage") || n.Contains("pole") || n.Contains("wire")
                || n.Contains("car") || n.Contains("roof") || n.Contains("lamp") || n.Contains("glow")
                || n.Contains("lantern") || n.Contains("iron") || n.Contains("fence") || n.Contains("handrail")
                || n.Contains("railing") || n.Contains("coping") || n.Contains("bench") || n.Contains("toy")
                || n.Contains("timber") || n.Contains("glass") || n.Contains("ivy") || n.Contains("gear")
                || n.Contains("sword") || n.Contains("vending") || n.Contains("decal") || n.Contains("wall"))
                return false;

            return n.StartsWith("m_road_", StringComparison.Ordinal)
                || n.StartsWith("arenabase_staticbatch", StringComparison.Ordinal)
                || n.StartsWith("citydress_staticbatch", StringComparison.Ordinal)
                || n.StartsWith("jp_river_banks", StringComparison.Ordinal)
                || n.StartsWith("o_jp_gas_station", StringComparison.Ordinal)
                || n.StartsWith("sr_quay_wood", StringComparison.Ordinal)
                || n.StartsWith("m_mod_", StringComparison.Ordinal)
                || n.StartsWith("m_ubw_", StringComparison.Ordinal)
                || n.StartsWith("m_path_", StringComparison.Ordinal)
                || n.StartsWith("m_bridgepavement", StringComparison.Ordinal)
                || n.StartsWith("m_bad_stonefloor", StringComparison.Ordinal)
                || n.StartsWith("m_ryuu", StringComparison.Ordinal)
                || n.StartsWith("outskirts_ground", StringComparison.Ordinal)
                || n.StartsWith("outskirts_roads", StringComparison.Ordinal)
                || n.StartsWith("outskirts_fields", StringComparison.Ordinal)
                || n.Contains("step") || n.Contains("stair") || n.Contains("kerb") || n.Contains("curb")
                || n.Contains("sidewalk") || n.Contains("plaza") || n.Contains("flagstone")
                || n.Contains("turf") || n.Contains("lawn") || n.Contains("sand") || n.Contains("gravel")
                || n.Contains("sando") || n.Contains("kidan") || n.Contains("pave") || n.Contains("floor")
                || n.Contains("road") || n.Contains("ground") || n.Contains("terrain") || n.Contains("deck")
                || n.Contains("court") || n.Contains("bridge") || n.Contains("apron");
        }

        void EnsureGroundSurfaces()
        {
            if (groundSurfacesBuilt) return;
            groundSurfacesBuilt = true;
            groundSurfaceMeshes.Clear();
            if (arenaBase != null) CollectGroundSurfacesUnder(arenaBase, ArenaZone, includeAllTerrain: false);
            if (relief != null) CollectGroundSurfacesUnder(relief, ArenaZone, includeAllTerrain: true);
            if (cityDress != null) CollectGroundSurfacesUnder(cityDress, ArenaZone, includeAllTerrain: false);
            if (river != null) CollectGroundSurfacesUnder(river, ArenaZone, includeAllTerrain: false);
            if (outskirtsPort != null) CollectGroundSurfacesUnder(outskirtsPort, ArenaZone, includeAllTerrain: false);
            foreach (var kv in extraZones)
            {
                if (kv.Value != null) CollectGroundSurfacesUnder(kv.Value, kv.Key, includeAllTerrain: false);
            }
        }

        void CollectGroundSurfacesUnder(Transform root, string zoneName, bool includeAllTerrain)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeSelf) continue;
                if (mr.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                if (IsLeafOrFoliageRenderer(mr)) continue;

                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

                var role = mr.GetComponent<MapSurfaceRole>();
                if (role != null)
                {
                    if (role.Role == MapSurfaceKind.Obstacle || role.Role == MapSurfaceKind.Water
                        || role.Role == MapSurfaceKind.Tree || role.IsOccluder)
                        continue;
                    if (role.Role != MapSurfaceKind.WalkableGround && !IsVisualGroundSurfaceName(mr.gameObject.name))
                        continue;
                }
                else
                {
                    if (includeAllTerrain)
                    {
                        string ln = mr.gameObject.name.ToLowerInvariant();
                        if (ln.StartsWith("@meshinstance", StringComparison.Ordinal) || ln.Contains("water") || ln.Contains("shadow"))
                            continue;
                    }
                    else if (!IsVisualGroundSurfaceName(mr.gameObject.name))
                    {
                        continue;
                    }
                }

                var wb = mr.bounds;
                if (wb.size.sqrMagnitude < 1e-4f)
                    wb = TransformMeshBounds(mr.transform.localToWorldMatrix, mf.sharedMesh.bounds);
                if (wb.size.x * wb.size.z < 0.04f) continue;

                groundSurfaceMeshes.Add(new GrappleObstacleEntry
                {
                    Renderer = mr,
                    Mesh = mf.sharedMesh,
                    Zone = zoneName,
                    WorldBounds = wb,
                    LocalBounds = mf.sharedMesh.bounds,
                });
            }
        }

        /// <summary>
        /// Samples the highest rendered 3D walkable ground/road/sidewalk/curb/stair surface at (<paramref name="worldX"/>, <paramref name="worldZ"/>)
        /// near <paramref name="navHintY"/>, bridging mismatches between the coarse nav heightmap and rendered road/curb/step meshes.
        /// </summary>
        public bool TrySampleVisualGroundY(float worldX, float worldZ, float navHintY, out float hitY)
        {
            hitY = navHintY;
            EnsureGroundSurfaces();
            if (groundSurfaceMeshes.Count == 0) return false;

            string activeZone = string.IsNullOrEmpty(shownZone) ? ArenaZone : shownZone;
            if (!string.Equals(visualGroundCacheZone, activeZone, StringComparison.Ordinal))
            {
                visualGroundCache.Clear();
                visualGroundCacheZone = activeZone;
            }
            int qx = Mathf.RoundToInt(worldX * 10f);
            int qz = Mathf.RoundToInt(worldZ * 10f);
            long cacheKey = ((long)qx << 32) ^ (uint)qz;
            if (visualGroundCache.TryGetValue(cacheKey, out float cachedY))
            {
                if (!float.IsNaN(cachedY))
                {
                    hitY = cachedY;
                    return true;
                }
                return false;
            }

            float minY = navHintY - 0.65f;
            float maxY = navHintY + 1.35f;
            float rayStartY = maxY + 0.60f;
            var worldOrigin = new Vector3(worldX, rayStartY, worldZ);

            float bestY = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < groundSurfaceMeshes.Count; i++)
            {
                var e = groundSurfaceMeshes[i];
                if (e.Zone != activeZone) continue;
                var wb = e.WorldBounds;
                if (worldX < wb.min.x - 0.02f || worldX > wb.max.x + 0.02f
                    || worldZ < wb.min.z - 0.02f || worldZ > wb.max.z + 0.02f)
                    continue;
                if (wb.max.y < minY || wb.min.y > maxY) continue;
                if (found && wb.max.y <= bestY) continue;
                if (e.Renderer == null || e.Mesh == null || !e.Renderer.enabled || !e.Renderer.gameObject.activeInHierarchy)
                    continue;

                var tr = e.Renderer.transform;
                var w2l = tr.worldToLocalMatrix;
                var l2w = tr.localToWorldMatrix;

                Vector3 localOrigin = w2l.MultiplyPoint3x4(worldOrigin);
                Vector3 localDir = w2l.MultiplyVector(Vector3.down);
                float localDirLen = localDir.magnitude;
                if (localDirLen < 1e-6f) continue;
                Vector3 localDirNorm = localDir / localDirLen;

                if (!TryClipRayToAabb(localOrigin, localDirNorm, e.LocalBounds.min, e.LocalBounds.max, out float tEnter, out float tExit))
                    continue;

                if (!e.MeshDataCached) BuildMeshSpatialGrid(e);
                var verts = e.Verts;
                var tris = e.Tris;
                if (verts == null || tris == null || tris.Length < 3) continue;

                if (e.HasGrid)
                {
                    int triCount = tris.Length / 3;
                    if (triStampScratch.Length < triCount)
                        triStampScratch = new int[Math.Max(triCount, triStampScratch.Length * 2)];
                    int stamp = ++rayStampCounter;
                    if (stamp == int.MaxValue)
                    {
                        Array.Clear(triStampScratch, 0, triStampScratch.Length);
                        stamp = rayStampCounter = 1;
                    }

                    Vector3 p0 = localOrigin + localDirNorm * tEnter;
                    Vector3 p1 = localOrigin + localDirNorm * tExit;
                    int cx0 = Math.Clamp((int)((MathF.Min(p0.x, p1.x) - e.GridMinX) * e.GridInvCellX), 0, ObstacleGridDim - 1);
                    int cx1 = Math.Clamp((int)((MathF.Max(p0.x, p1.x) - e.GridMinX) * e.GridInvCellX), 0, ObstacleGridDim - 1);
                    int cz0 = Math.Clamp((int)((MathF.Min(p0.z, p1.z) - e.GridMinZ) * e.GridInvCellZ), 0, ObstacleGridDim - 1);
                    int cz1 = Math.Clamp((int)((MathF.Max(p0.z, p1.z) - e.GridMinZ) * e.GridInvCellZ), 0, ObstacleGridDim - 1);

                    var offsets = e.CellOffsets;
                    var cellTris = e.CellTris;
                    for (int cz = cz0; cz <= cz1; cz++)
                    {
                        int row = cz * ObstacleGridDim;
                        for (int cx = cx0; cx <= cx1; cx++)
                        {
                            int cellIdx = row + cx;
                            int start = offsets[cellIdx];
                            int end = offsets[cellIdx + 1];
                            for (int k = start; k < end; k++)
                            {
                                int t = cellTris[k];
                                int triIdx = t / 3;
                                if (triStampScratch[triIdx] == stamp) continue;
                                triStampScratch[triIdx] = stamp;

                                if (!IntersectRayTriangle(localOrigin, localDirNorm, verts[tris[t]], verts[tris[t + 1]], verts[tris[t + 2]], out float localT, out var localN))
                                    continue;
                                float y = rayStartY - (localT / localDirLen);
                                if (y < minY || y > maxY || y <= bestY) continue;
                                Vector3 wn = l2w.MultiplyVector(localN);
                                float wnSq = wn.sqrMagnitude;
                                if (wnSq < 1e-8f || (wn.y * wn.y) < 0.35f * 0.35f * wnSq) continue;
                                bestY = y;
                                found = true;
                            }
                        }
                    }
                }
                else
                {
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        if (!IntersectRayTriangle(localOrigin, localDirNorm, verts[tris[t]], verts[tris[t + 1]], verts[tris[t + 2]], out float localT, out var localN))
                            continue;
                        float y = rayStartY - (localT / localDirLen);
                        if (y < minY || y > maxY || y <= bestY) continue;
                        Vector3 wn = l2w.MultiplyVector(localN);
                        float wnSq = wn.sqrMagnitude;
                        if (wnSq < 1e-8f || (wn.y * wn.y) < 0.35f * 0.35f * wnSq) continue;
                        bestY = y;
                        found = true;
                    }
                }
            }

            if (visualGroundCache.Count >= 16384) visualGroundCache.Clear();
            visualGroundCache[cacheKey] = found ? bestY : float.NaN;
            if (found) hitY = bestY;
            return found;
        }

        static Bounds TransformMeshBounds(Matrix4x4 l2w, Bounds local)
        {
            Vector3 c = l2w.MultiplyPoint3x4(local.center);
            Vector3 e = local.extents;
            Vector3 ax = new Vector3(MathF.Abs(l2w.m00), MathF.Abs(l2w.m10), MathF.Abs(l2w.m20)) * e.x;
            Vector3 ay = new Vector3(MathF.Abs(l2w.m01), MathF.Abs(l2w.m11), MathF.Abs(l2w.m21)) * e.y;
            Vector3 az = new Vector3(MathF.Abs(l2w.m02), MathF.Abs(l2w.m12), MathF.Abs(l2w.m22)) * e.z;
            return new Bounds(c, (ax + ay + az) * 2f);
        }

        /// <summary>
        /// Validates that a wall hit lies on a real wide flat vertical wall (not a lamppost, tree trunk, corner cheek,
        /// or narrow trim) by probing along the wall tangent at <paramref name="groundY"/> + 1.12 m, shifting inward from
        /// corners when one side extends onto a flat facade.
        /// </summary>
        public bool TryValidateFlatWallFace(
            Vector3 approxHit,
            Vector3 approxOutNormal,
            float groundY,
            float halfWidthMeters,
            out Vector3 snappedHit,
            out Vector3 snappedNormal)
        {
            snappedHit = approxHit;
            snappedNormal = approxOutNormal;

            var n = new Vector3(approxOutNormal.x, 0f, approxOutNormal.z);
            if (n.sqrMagnitude < 1e-5f) return false;
            n.Normalize();

            var tan = new Vector3(-n.z, 0f, n.x);
            float probeY = groundY + 1.12f;
            float standBack = 1.05f;
            float maxRay = 2.60f;
            const float minNormalDot = 0.85f;
            const float maxDepthDelta = 0.28f;

            bool ProbeOffset(float alongTan, out Vector3 hPos, out Vector3 hNrm)
            {
                hPos = default;
                hNrm = n;
                var start = new Vector3(approxHit.x, probeY, approxHit.z) + tan * alongTan + n * standBack;
                var ray = new Ray(start, -n);
                if (!TryRayObstacle(ray, start, maxRay, out var hit, out var rawN)) return false;
                if (MathF.Abs(rawN.y) >= 0.45f) return false;
                var horizN = new Vector3(rawN.x, 0f, rawN.z);
                if (horizN.sqrMagnitude < 1e-4f) return false;
                horizN.Normalize();
                if (Vector3.Dot(horizN, n) < minNormalDot) return false;
                hPos = hit;
                hNrm = horizN;
                return true;
            }

            bool hasC = ProbeOffset(0f, out var hitC, out var nC);
            if (!hasC) return false;

            float refDepth = Vector3.Dot(hitC, n);
            bool hasL = ProbeOffset(-halfWidthMeters, out var hitL, out var nL)
                && MathF.Abs(Vector3.Dot(hitL, n) - refDepth) <= maxDepthDelta;
            bool hasR = ProbeOffset(halfWidthMeters, out var hitR, out var nR)
                && MathF.Abs(Vector3.Dot(hitR, n) - refDepth) <= maxDepthDelta;

            if (hasL && hasR)
            {
                Vector3 avgN = (nC + nL + nR);
                avgN = avgN.sqrMagnitude > 1e-5f ? avgN.normalized : nC;
                // Choose the frontmost plane among the 3 probes so recessed windows/seams never bury the zipper.
                float maxD = MathF.Max(Vector3.Dot(hitC, avgN), MathF.Max(Vector3.Dot(hitL, avgN), Vector3.Dot(hitR, avgN)));
                float curD = Vector3.Dot(hitC, avgN);
                snappedNormal = avgN;
                snappedHit = new Vector3(hitC.x, probeY, hitC.z) + avgN * MathF.Max(0f, maxD - curD);
                return true;
            }

            // Clicked near a building corner: shift inward toward whichever side continues as a flat wall!
            if (hasL != hasR)
            {
                float dirSign = hasR ? 1f : -1f;
                Vector3 sideHit = hasR ? hitR : hitL;
                Vector3 sideN = hasR ? nR : nL;
                if (ProbeOffset(dirSign * (halfWidthMeters * 2f), out var hitFar, out var nFar)
                    && MathF.Abs(Vector3.Dot(hitFar, n) - refDepth) <= maxDepthDelta)
                {
                    Vector3 avgN = (nC + sideN + nFar);
                    avgN = avgN.sqrMagnitude > 1e-5f ? avgN.normalized : sideN;
                    float maxD = MathF.Max(Vector3.Dot(sideHit, avgN), MathF.Max(Vector3.Dot(hitC, avgN), Vector3.Dot(hitFar, avgN)));
                    float curD = Vector3.Dot(sideHit, avgN);
                    snappedNormal = avgN;
                    snappedHit = new Vector3(sideHit.x, probeY, sideHit.z) + avgN * MathF.Max(0f, maxD - curD);
                    return true;
                }
            }

            return false;
        }

        static bool IntersectRayTriangle(Vector3 orig, Vector3 dir, Vector3 v0, Vector3 v1, Vector3 v2, out float t, out Vector3 normal)
        {
            t = 0f;
            normal = Vector3.up;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (MathF.Abs(det) < 1e-6f) return false;
            float invDet = 1f / det;
            Vector3 s = orig - v0;
            float u = Vector3.Dot(s, p) * invDet;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(dir, q) * invDet;
            if (v < 0f || u + v > 1f) return false;
            float hitT = Vector3.Dot(e2, q) * invDet;
            if (hitT <= 0.001f) return false;
            t = hitT;
            normal = Vector3.Cross(e1, e2);
            if (det < 0f) normal = -normal;
            return true;
        }
    }
}
