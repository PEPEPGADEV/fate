using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>Shared connected-component island clustering over mesh triangles with AABB proximity merging.</summary>
    public static class MeshClusterUtils
    {
        public static List<(Bounds bounds, int vertCount)> ClusterMeshIslands(
            MeshFilter mf, Mesh mesh, Vector3[] verts, float clusterDistMeters) =>
            ClusterMeshIslands(mf, mesh, verts, clusterDistMeters, out _, out _, out _, out _);

        public static List<(Bounds bounds, int vertCount)> ClusterMeshIslands(
            MeshFilter mf, Mesh mesh, Vector3[] verts, float clusterDistMeters,
            out Vector3[] worldVerts, out int[][] subTris, out int[] vertIsland, out int[] islandCluster)
        {
            var l2w = mf.transform.localToWorldMatrix;
            worldVerts = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) worldVerts[i] = l2w.MultiplyPoint3x4(verts[i]);

            var parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }

            int subCount = mesh.subMeshCount;
            subTris = new int[subCount][];
            for (int s = 0; s < subCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                subTris[s] = tris;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Union(tris[t], tris[t + 1]);
                    Union(tris[t + 1], tris[t + 2]);
                }
            }

            var islandIdxByRoot = new Dictionary<int, int>(64);
            var islandBounds = new List<Bounds>(64);
            var islandCounts = new List<int>(64);
            vertIsland = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                int r = Find(i);
                if (!islandIdxByRoot.TryGetValue(r, out int idx))
                {
                    idx = islandBounds.Count;
                    islandIdxByRoot[r] = idx;
                    islandBounds.Add(new Bounds(worldVerts[i], Vector3.zero));
                    islandCounts.Add(1);
                }
                else
                {
                    var b = islandBounds[idx];
                    b.Encapsulate(worldVerts[i]);
                    islandBounds[idx] = b;
                    islandCounts[idx]++;
                }
                vertIsland[i] = idx;
            }

            int islandCount = islandBounds.Count;
            islandCluster = new int[islandCount];
            for (int i = 0; i < islandCount; i++) islandCluster[i] = -1;
            var clusters = new List<(Bounds, int)>(32);

            for (int i = 0; i < islandCount; i++)
            {
                if (islandCluster[i] >= 0) continue;
                int cid = clusters.Count;
                islandCluster[i] = cid;
                var b = islandBounds[i];
                int vc = islandCounts[i];
                bool grew = clusterDistMeters >= 0f;
                while (grew)
                {
                    grew = false;
                    var expanded = new Bounds(b.center, b.size + new Vector3(clusterDistMeters * 2f, 1.5f, clusterDistMeters * 2f));
                    for (int j = i + 1; j < islandCount; j++)
                    {
                        if (islandCluster[j] >= 0) continue;
                        if (expanded.Intersects(islandBounds[j]))
                        {
                            islandCluster[j] = cid;
                            b.Encapsulate(islandBounds[j]);
                            vc += islandCounts[j];
                            grew = true;
                        }
                    }
                }
                clusters.Add((b, vc));
            }
            return clusters;
        }
    }
}
