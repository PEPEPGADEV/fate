using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic rest-pose Baked Ambient Occlusion &amp; normalized character Height [0..1] baker
    /// run during hero/master FBX import (<see cref="HeroModelPostprocessor"/>).
    /// Encodes into <see cref="Mesh.uv2"/> (<c>TEXCOORD1</c>) using zero-default-safe channels:
    /// <list type="bullet">
    ///   <item><c>uv2.x</c> = soft crevice occlusion in [0..0.62] (<c>0</c> = unoccluded / unbaked fallback).</item>
    ///   <item><c>uv2.y</c> = <c>0.01 + height01 * 0.99</c> (<c>0</c> = unbaked fallback).</item>
    /// </list>
    /// Uses spatial-voxel Bunnell disk-element surfel occlusion (~10-20 ms per character, zero runtime GPU cost).
    /// </summary>
    static class HeroMeshAoBaker
    {
        const float VoxelSize = 0.048f;
        const float MaxAoRadius = 0.42f;
        const float MaxAoRadiusSq = MaxAoRadius * MaxAoRadius;
        const float MinDistSq = 0.00045f;
        const float MaxSurfelArea = 0.0085f;
        const float MaxOcclusion = 0.60f;
        const float AoGain = 0.88f;

        struct Surfel
        {
            public float Px, Py, Pz;
            public float Nx, Ny, Nz;
            public float Area;
        }

        struct VoxelAccum
        {
            public Vector3 WeightedPos;
            public Vector3 WeightedNormal;
            public float Area;
        }

        struct RendererMeshInfo
        {
            public Mesh Mesh;
            public Matrix4x4 LocalToRoot;
            public Matrix4x4 NormalToRoot;
            public float AoWeight;
        }

        public static void BakeRestPoseAoAndHeight(GameObject root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Matrix4x4 worldToRoot = root.transform.worldToLocalMatrix;
            var meshInfos = new List<RendererMeshInfo>(renderers.Length);
            var seenMeshes = new HashSet<Mesh>();
            int totalVerts = 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh
                    : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh == null || mesh.vertexCount == 0 || !seenMeshes.Add(mesh)) continue;

                Matrix4x4 l2r = worldToRoot * r.transform.localToWorldMatrix;
                Matrix4x4 n2r = l2r.inverse.transpose;
                meshInfos.Add(new RendererMeshInfo
                {
                    Mesh = mesh,
                    LocalToRoot = l2r,
                    NormalToRoot = n2r,
                    AoWeight = EstimateAoWeight(r),
                });
                totalVerts += mesh.vertexCount;
            }

            if (meshInfos.Count == 0 || totalVerts == 0) return;

            // Pass 1: transform vertices/normals into root-local space, find robust 2%..98% Y bounds,
            // and accumulate spatial-voxel surfels across all character geosets.
            var transformedPos = new Vector3[meshInfos.Count][];
            var transformedNorm = new Vector3[meshInfos.Count][];
            float rawMinY = float.PositiveInfinity;
            float rawMaxY = float.NegativeInfinity;

            for (int m = 0; m < meshInfos.Count; m++)
            {
                var info = meshInfos[m];
                var verts = info.Mesh.vertices;
                var norms = info.Mesh.normals;
                int vc = verts.Length;
                var pArr = new Vector3[vc];
                var nArr = new Vector3[vc];
                bool hasNorms = norms != null && norms.Length == vc;

                for (int v = 0; v < vc; v++)
                {
                    Vector3 p = info.LocalToRoot.MultiplyPoint3x4(verts[v]);
                    pArr[v] = p;
                    if (p.y < rawMinY) rawMinY = p.y;
                    if (p.y > rawMaxY) rawMaxY = p.y;

                    Vector3 n = hasNorms ? info.NormalToRoot.MultiplyVector(norms[v]) : Vector3.up;
                    float lenSq = n.sqrMagnitude;
                    nArr[v] = lenSq > 1e-8f ? n / Mathf.Sqrt(lenSq) : Vector3.up;
                }
                transformedPos[m] = pArr;
                transformedNorm[m] = nArr;
            }

            float yLow = rawMinY;
            float yHigh = rawMaxY;
            if (rawMaxY - rawMinY > 0.1f)
            {
                const int bins = 64;
                var hist = new int[bins];
                float invRange = (bins - 1) / (rawMaxY - rawMinY);
                for (int m = 0; m < meshInfos.Count; m++)
                {
                    var pArr = transformedPos[m];
                    for (int v = 0; v < pArr.Length; v++)
                    {
                        int b = Mathf.Clamp((int)((pArr[v].y - rawMinY) * invRange), 0, bins - 1);
                        hist[b]++;
                    }
                }
                int lowTarget = Mathf.Max(1, Mathf.FloorToInt(totalVerts * 0.02f));
                int highTarget = Mathf.Max(lowTarget + 1, Mathf.CeilToInt(totalVerts * 0.98f));
                int acc = 0;
                bool gotLow = false;
                for (int b = 0; b < bins; b++)
                {
                    acc += hist[b];
                    if (!gotLow && acc >= lowTarget)
                    {
                        yLow = rawMinY + (b / (float)(bins - 1)) * (rawMaxY - rawMinY);
                        gotLow = true;
                    }
                    if (acc >= highTarget)
                    {
                        yHigh = rawMinY + (b / (float)(bins - 1)) * (rawMaxY - rawMinY);
                        break;
                    }
                }
            }
            float heightSpan = Mathf.Max(0.45f, yHigh - yLow);

            var voxels = new Dictionary<long, VoxelAccum>(512);
            float invVoxel = 1f / VoxelSize;

            for (int m = 0; m < meshInfos.Count; m++)
            {
                var mesh = meshInfos[m].Mesh;
                var pArr = transformedPos[m];
                int subCount = mesh.subMeshCount;
                for (int s = 0; s < subCount; s++)
                {
                    var tris = mesh.GetTriangles(s);
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        Vector3 v0 = pArr[tris[t]];
                        Vector3 v1 = pArr[tris[t + 1]];
                        Vector3 v2 = pArr[tris[t + 2]];
                        Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                        float mag = cross.magnitude;
                        if (mag < 1e-6f) continue;

                        float area = mag * 0.5f;
                        Vector3 tn = cross / mag;
                        Vector3 c = (v0 + v1 + v2) * (1f / 3f);

                        int vx = Mathf.FloorToInt(c.x * invVoxel);
                        int vy = Mathf.FloorToInt(c.y * invVoxel);
                        int vz = Mathf.FloorToInt(c.z * invVoxel);
                        long key = PackVoxelKey(vx, vy, vz);
                        if (voxels.TryGetValue(key, out var a))
                        {
                            a.WeightedPos += c * area;
                            a.WeightedNormal += tn * area;
                            a.Area += area;
                            voxels[key] = a;
                        }
                        else
                        {
                            voxels[key] = new VoxelAccum
                            {
                                WeightedPos = c * area,
                                WeightedNormal = tn * area,
                                Area = area,
                            };
                        }
                    }
                }
            }

            if (voxels.Count == 0) return;

            var surfels = new Surfel[voxels.Count];
            int sc = 0;
            foreach (var kv in voxels)
            {
                var a = kv.Value;
                if (a.Area <= 1e-6f) continue;
                Vector3 pos = a.WeightedPos / a.Area;
                Vector3 n = a.WeightedNormal;
                float nLen = n.magnitude;
                if (nLen > 1e-5f) n /= nLen;
                else n = Vector3.up;
                surfels[sc++] = new Surfel
                {
                    Px = pos.x,
                    Py = pos.y,
                    Pz = pos.z,
                    Nx = n.x,
                    Ny = n.y,
                    Nz = n.z,
                    Area = Mathf.Min(a.Area, MaxSurfelArea),
                };
            }

            // Pass 2: compute smooth Bunnell hemisphere occlusion + normalized height per vertex into UV2.
            const float invPi = 1f / Mathf.PI;
            const float invMaxR2 = 1f / MaxAoRadiusSq;

            for (int m = 0; m < meshInfos.Count; m++)
            {
                var info = meshInfos[m];
                var pArr = transformedPos[m];
                var nArr = transformedNorm[m];
                int vc = pArr.Length;
                var uv2 = new Vector2[vc];
                float aoWeight = info.AoWeight;

                for (int v = 0; v < vc; v++)
                {
                    Vector3 p = pArr[v];
                    float h01 = Mathf.Clamp01((p.y - yLow) / heightSpan);
                    float occ = 0f;

                    if (aoWeight > 0.001f)
                    {
                        Vector3 n = nArr[v];
                        float px = p.x, py = p.y, pz = p.z;
                        float nx = n.x, ny = n.y, nz = n.z;

                        for (int k = 0; k < sc; k++)
                        {
                            float dx = surfels[k].Px - px;
                            float dy = surfels[k].Py - py;
                            float dz = surfels[k].Pz - pz;
                            float d2 = dx * dx + dy * dy + dz * dz;
                            if (d2 < MinDistSq || d2 > MaxAoRadiusSq) continue;

                            float invD = 1f / Mathf.Sqrt(d2);
                            float cosTheta = (nx * dx + ny * dy + nz * dz) * invD;
                            if (cosTheta <= 0.05f) continue;

                            float cosPhi = Mathf.Abs((surfels[k].Nx * dx + surfels[k].Ny * dy + surfels[k].Nz * dz) * invD);
                            float distFade = 1f - d2 * invMaxR2;
                            float solidAngle = 1f - 1f / Mathf.Sqrt(surfels[k].Area * invPi / d2 + 1f);
                            occ += solidAngle * cosTheta * (0.35f + 0.65f * cosPhi) * distFade;
                        }
                        occ = Mathf.Clamp(occ * AoGain * aoWeight, 0f, MaxOcclusion);
                    }

                    uv2[v] = new Vector2(occ, 0.01f + h01 * 0.99f);
                }

                info.Mesh.uv2 = uv2;
            }
        }

        static float EstimateAoWeight(Renderer r)
        {
            var mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) return 1f;
            bool anyEye = false;
            bool anyFace = false;
            bool anyOther = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var mat = mats[i];
                if (mat == null) continue;
                if (mat.HasProperty("_SurfaceProfile"))
                {
                    int p = Mathf.RoundToInt(mat.GetFloat("_SurfaceProfile"));
                    if (p == 5) { anyEye = true; continue; }
                    if (p == 1) { anyFace = true; continue; }
                    anyOther = true;
                }
                else
                {
                    anyOther = true;
                }
            }
            if (anyEye && !anyFace && !anyOther) return 0f;
            if (anyFace && !anyOther) return 0.50f;
            return 1f;
        }

        static long PackVoxelKey(int x, int y, int z)
        {
            long lx = (x + 1048576L) & 0x1FFFFFL;
            long ly = (y + 1048576L) & 0x1FFFFFL;
            long lz = (z + 1048576L) & 0x1FFFFFL;
            return (lx << 42) | (ly << 21) | lz;
        }
    }
}
