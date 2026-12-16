using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Procedural 3D mesh builders, recursive BSP chunk slicing, clipped multi-cut zipper rim builders,
    /// and convex support-hull math for Sticky Fingers character zipper effects &amp; Arrivederci shatter.
    /// </summary>
    public sealed partial class BrunoBodyZipperVfx
    {
        static Vector3[] chunkSupportDirs;
        static readonly List<Vector3> chunkScratchVerts = new List<Vector3>(4096);

        // =========================================================================
        // RECURSIVE BSP CHUNK SLICING & CLIPPED MULTI-CUT SEAM RIM HELPERS
        // =========================================================================

        static bool SliceRenderersToBsp(
            Renderer[] renderers, Renderer skipRenderer,
            Vector3 planeOrigin, Vector3 planeNormal, Vector3 hintDir, Material capMat,
            out BspPiece negPiece, out BspPiece posPiece)
        {
            negPiece = posPiece = null;
            var negParts = new List<MeshBisector.BisectPart>(8);
            var posParts = new List<MeshBisector.BisectPart>(8);
            var loops = new List<List<Vector3>>(4);
            if (!MeshBisector.ExtractPlaneHalves(renderers, skipRenderer, planeOrigin, planeNormal, hintDir, capMat, negParts, posParts, loops))
                return false;
            if (negParts.Count == 0 || posParts.Count == 0)
            {
                DisposeParts(negParts);
                DisposeParts(posParts);
                return false;
            }

            var worldSegs = LoopsToWorldSegments(loops, planeOrigin);
            negPiece = new BspPiece
            {
                Origin = planeOrigin,
                Parts = negParts,
                Seams = new List<ClippedSeamRim>(4)
                {
                    new ClippedSeamRim { PlaneNormal = planeNormal, SideSign = -1f, WorldSegments = new List<(Vector3, Vector3)>(worldSegs) },
                },
            };
            posPiece = new BspPiece
            {
                Origin = planeOrigin,
                Parts = posParts,
                Seams = new List<ClippedSeamRim>(4)
                {
                    new ClippedSeamRim { PlaneNormal = planeNormal, SideSign = +1f, WorldSegments = worldSegs },
                },
            };
            return true;
        }

        // Slices an existing BspPiece along a new plane, clipping its prior zipper seams so teeth never overhang cut corners!
        static bool SliceBspPiece(
            BspPiece parent, Vector3 planeOrigin, Vector3 planeNormal, Vector3 hintDir, Material capMat,
            out BspPiece negChild, out BspPiece posChild)
        {
            negChild = posChild = null;
            if (parent == null || parent.Parts == null || parent.Parts.Count == 0) return false;

            var negParts = new List<MeshBisector.BisectPart>(8);
            var posParts = new List<MeshBisector.BisectPart>(8);
            var newLoops = new List<List<Vector3>>(4);
            bool ok = MeshBisector.ExtractPlaneHalvesFromParts(
                parent.Parts, parent.Origin, planeOrigin, planeNormal, hintDir, capMat, negParts, posParts, newLoops);

            if (!ok || negParts.Count == 0 || posParts.Count == 0)
            {
                DisposeParts(negParts);
                DisposeParts(posParts);
                return false;
            }

            // Dispose replaced parent meshes now that both children succeeded cleanly
            DisposeParts(parent.Parts);

            var negSeams = new List<ClippedSeamRim>(parent.Seams.Count + 1);
            var posSeams = new List<ClippedSeamRim>(parent.Seams.Count + 1);
            for (int s = 0; s < parent.Seams.Count; s++)
            {
                var seam = parent.Seams[s];
                var nSegs = ClipSegmentsByHalfSpace(seam.WorldSegments, planeOrigin, planeNormal, keepPos: false);
                var pSegs = ClipSegmentsByHalfSpace(seam.WorldSegments, planeOrigin, planeNormal, keepPos: true);
                if (nSegs.Count > 0) negSeams.Add(new ClippedSeamRim { PlaneNormal = seam.PlaneNormal, SideSign = seam.SideSign, WorldSegments = nSegs });
                if (pSegs.Count > 0) posSeams.Add(new ClippedSeamRim { PlaneNormal = seam.PlaneNormal, SideSign = seam.SideSign, WorldSegments = pSegs });
            }

            var newWorldSegs = LoopsToWorldSegments(newLoops, planeOrigin);
            if (newWorldSegs.Count > 0)
            {
                negSeams.Add(new ClippedSeamRim { PlaneNormal = planeNormal, SideSign = -1f, WorldSegments = new List<(Vector3, Vector3)>(newWorldSegs) });
                posSeams.Add(new ClippedSeamRim { PlaneNormal = planeNormal, SideSign = +1f, WorldSegments = newWorldSegs });
            }

            negChild = new BspPiece { Origin = planeOrigin, Parts = negParts, Seams = negSeams };
            posChild = new BspPiece { Origin = planeOrigin, Parts = posParts, Seams = posSeams };
            return true;
        }

        static List<(Vector3 a, Vector3 b)> LoopsToWorldSegments(List<List<Vector3>> localLoops, Vector3 origin)
        {
            var segs = new List<(Vector3 a, Vector3 b)>(96);
            if (localLoops == null) return segs;
            for (int l = 0; l < localLoops.Count; l++)
            {
                float perim = LoopPerimeter(localLoops[l]);
                if (l > 0 && perim < 0.20f) continue;
                if (perim < 0.12f) continue;
                int targetPts = Mathf.Clamp(Mathf.RoundToInt(perim / 0.028f), 16, 56);
                var clean = ResampleClosedLoop(localLoops[l], targetPts, smoothPasses: 2);
                int n = clean.Count;
                for (int i = 0; i < n; i++)
                    segs.Add((origin + clean[i], origin + clean[(i + 1) % n]));
            }
            return segs;
        }

        static List<(Vector3 a, Vector3 b)> ClipSegmentsByHalfSpace(
            List<(Vector3 a, Vector3 b)> src, Vector3 planeOrigin, Vector3 planeNormal, bool keepPos)
        {
            var dst = new List<(Vector3 a, Vector3 b)>(src.Count);
            for (int i = 0; i < src.Count; i++)
            {
                Vector3 a = src[i].a, b = src[i].b;
                float da = Vector3.Dot(a - planeOrigin, planeNormal);
                float db = Vector3.Dot(b - planeOrigin, planeNormal);
                bool aIn = keepPos ? da >= 0f : da <= 0f;
                bool bIn = keepPos ? db >= 0f : db <= 0f;
                if (aIn && bIn) dst.Add((a, b));
                else if (aIn != bIn)
                {
                    float t = Mathf.Clamp01(da / (da - db));
                    Vector3 m = Vector3.Lerp(a, b, t);
                    if (aIn && (m - a).sqrMagnitude > 1e-6f) dst.Add((a, m));
                    else if (bIn && (b - m).sqrMagnitude > 1e-6f) dst.Add((m, b));
                }
            }
            return dst;
        }

        // Stamps 3D golden zipper teeth + cream stitched cloth tape along every surviving clipped cut rim on a chunk!
        static bool BuildClippedSeamsRim(
            List<ClippedSeamRim> seams, Vector3 chunkCenter, float toothScale, float tapeW,
            Mesh teethMesh, Mesh tapeMesh, out Vector3 sliderLocalPos, out Quaternion sliderLocalRot)
        {
            sliderLocalPos = Vector3.zero;
            sliderLocalRot = Quaternion.identity;
            bool hasSlider = false;

            var tPos = new List<Vector3>(1024);
            var tNrm = new List<Vector3>(1024);
            var tUv0 = new List<Vector2>(1024);
            var tCol = new List<Color>(1024);
            var tTri = new List<int>(2048);

            var cPos = new List<Vector3>(256);
            var cNrm = new List<Vector3>(256);
            var cTan = new List<Vector4>(256);
            var cUv0 = new List<Vector2>(256);
            var cUv1 = new List<Vector2>(256);
            var cCol = new List<Color>(256);
            var cTri = new List<int>(512);

            float pitch = 0.068f * toothScale;
            float tSize = 0.080f * toothScale;
            float outClear = 0.011f * toothScale;

            for (int si = 0; si < seams.Count; si++)
            {
                var seam = seams[si];
                var segs = seam.WorldSegments;
                if (segs == null || segs.Count == 0) continue;

                // Skip tiny stray sliver rims (< 12 cm total length) left by boot/scabbard corners
                float totalSeamLen = 0f;
                for (int i = 0; i < segs.Count; i++) totalSeamLen += Vector3.Distance(segs[i].a, segs[i].b);
                if (totalSeamLen < 0.12f) continue;

                float accumArc = 0f;
                float nextToothArc = pitch * (seam.SideSign > 0f ? 0.5f : 0.25f);

                for (int i = 0; i < segs.Count; i++)
                {
                    Vector3 a = segs[i].a - chunkCenter;
                    Vector3 b = segs[i].b - chunkCenter;
                    Vector3 edge = b - a;
                    float segLen = edge.magnitude;
                    if (segLen < 0.004f) continue;

                    Vector3 tan = edge / segLen;
                    Vector3 outN = Vector3.Cross(seam.PlaneNormal, tan);
                    if (outN.sqrMagnitude < 1e-5f) continue;
                    outN.Normalize();
                    Vector4 tan4 = new Vector4(tan.x, tan.y, tan.z, 1f);

                    // Stitched cream cloth tape quad along this cut segment
                    int vBase = cPos.Count;
                    Vector3 aIn = a + outN * outClear;
                    Vector3 bIn = b + outN * outClear;
                    Vector3 aOut = a + outN * (outClear * 0.85f) + seam.PlaneNormal * (seam.SideSign * tapeW);
                    Vector3 bOut = b + outN * (outClear * 0.85f) + seam.PlaneNormal * (seam.SideSign * tapeW);

                    cPos.Add(aIn);  cNrm.Add(outN); cTan.Add(tan4); cUv0.Add(new Vector2(accumArc, 0f));          cUv1.Add(new Vector2(1f, 0f)); cCol.Add(Color.white);
                    cPos.Add(aOut); cNrm.Add(outN); cTan.Add(tan4); cUv0.Add(new Vector2(accumArc, 1f));          cUv1.Add(new Vector2(1f, 0f)); cCol.Add(Color.white);
                    cPos.Add(bIn);  cNrm.Add(outN); cTan.Add(tan4); cUv0.Add(new Vector2(accumArc + segLen, 0f)); cUv1.Add(new Vector2(1f, 0f)); cCol.Add(Color.white);
                    cPos.Add(bOut); cNrm.Add(outN); cTan.Add(tan4); cUv0.Add(new Vector2(accumArc + segLen, 1f)); cUv1.Add(new Vector2(1f, 0f)); cCol.Add(Color.white);
                    BrunoZipperVfx.AddTriOutward(cTri, cPos, vBase, vBase + 2, vBase + 3, outN);
                    BrunoZipperVfx.AddTriOutward(cTri, cPos, vBase, vBase + 3, vBase + 1, outN);

                    // Stamp evenly-spaced 3D golden teeth along this segment!
                    while (nextToothArc <= accumArc + segLen)
                    {
                        float frac = Mathf.Clamp01((nextToothArc - accumArc) / segLen);
                        Vector3 p = Vector3.Lerp(a, b, frac);
                        Vector3 toothInwardX = -seam.SideSign * seam.PlaneNormal;
                        Vector3 toothUpY = outN;
                        Vector3 toothSeamZ = Vector3.Cross(toothInwardX, toothUpY).normalized;
                        Vector3 origin = p + outN * (outClear + 0.002f) + seam.PlaneNormal * (seam.SideSign * 0.020f * toothScale);
                        BrunoZipperVfx.StampTooth(tPos, tNrm, tUv0, tCol, tTri, origin, toothInwardX, toothUpY, toothSeamZ, tSize, 0.5f, 1f);

                        if (!hasSlider && accumArc > 0.08f)
                        {
                            sliderLocalPos = p + outN * (outClear + 0.005f);
                            sliderLocalRot = Quaternion.LookRotation(tan, outN) * Quaternion.Euler(18f, 0f, 0f);
                            hasSlider = true;
                        }
                        nextToothArc += pitch;
                    }
                    accumArc += segLen;
                }
            }

            BrunoZipperVfx.ApplyMeshData(teethMesh, tPos, tNrm, null, tUv0, null, tCol, tTri);
            BrunoZipperVfx.ApplyMeshData(tapeMesh, cPos, cNrm, cTan, cUv0, cUv1, cCol, cTri);
            return hasSlider;
        }

        static Vector3 ComputePieceWorldCenter(BspPiece piece)
        {
            Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool any = false;
            for (int p = 0; p < piece.Parts.Count; p++)
            {
                var mesh = piece.Parts[p].Mesh;
                if (mesh == null) continue;
                chunkScratchVerts.Clear();
                mesh.GetVertices(chunkScratchVerts);
                int vCount = chunkScratchVerts.Count;
                if (vCount == 0) continue;
                int step = vCount > 1000 ? 2 : 1;
                for (int i = 0; i < vCount; i += step)
                {
                    Vector3 v = piece.Origin + chunkScratchVerts[i];
                    mn = Vector3.Min(mn, v);
                    mx = Vector3.Max(mx, v);
                    any = true;
                }
            }
            return any ? (mn + mx) * 0.5f : piece.Origin;
        }

        static void ShiftMeshVertices(Mesh mesh, Vector3 delta)
        {
            if (mesh == null) return;
            chunkScratchVerts.Clear();
            mesh.GetVertices(chunkScratchVerts);
            int vCount = chunkScratchVerts.Count;
            for (int i = 0; i < vCount; i++) chunkScratchVerts[i] += delta;
            mesh.SetVertices(chunkScratchVerts);
            mesh.RecalculateBounds();
        }

        static Vector3[] ComputeChunkSupportPoints(List<MeshBisector.BisectPart> parts)
        {
            if (chunkSupportDirs == null)
            {
                var dirs = new List<Vector3>(26);
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            if (x != 0 || y != 0 || z != 0) dirs.Add(new Vector3(x, y, z).normalized);
                chunkSupportDirs = dirs.ToArray();
            }

            var bestDots = new float[chunkSupportDirs.Length];
            var bestPts = new Vector3[chunkSupportDirs.Length];
            for (int d = 0; d < bestDots.Length; d++) bestDots[d] = float.NegativeInfinity;
            bool any = false;

            for (int p = 0; p < parts.Count; p++)
            {
                var mesh = parts[p].Mesh;
                if (mesh == null) continue;
                chunkScratchVerts.Clear();
                mesh.GetVertices(chunkScratchVerts);
                int vCount = chunkScratchVerts.Count;
                if (vCount == 0) continue;
                int step = vCount > 1200 ? 2 : 1;
                for (int i = 0; i < vCount; i += step)
                {
                    Vector3 v = chunkScratchVerts[i];
                    any = true;
                    for (int d = 0; d < chunkSupportDirs.Length; d++)
                    {
                        float dot = Vector3.Dot(v, chunkSupportDirs[d]);
                        if (dot > bestDots[d]) { bestDots[d] = dot; bestPts[d] = v; }
                    }
                }
            }
            return any ? bestPts : new[] { Vector3.zero };
        }

        static void DisposeParts(List<MeshBisector.BisectPart> parts)
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].Mesh != null) DestroySafe(parts[i].Mesh);
            parts.Clear();
        }

        // =========================================================================
        // 2-PIECE SPLIT RIMS, BRIDGE WISPS & BODY SLASH MESH BUILDERS
        // =========================================================================

        static readonly List<Vector3> bridgeVerts = new List<Vector3>(320);
        static readonly List<Vector3> bridgeNrms = new List<Vector3>(320);
        static readonly List<Vector2> bridgeUvs = new List<Vector2>(320);
        static readonly List<Color> bridgeCols = new List<Color>(320);
        static readonly List<int> bridgeTris = new List<int>(512);
        static readonly Vector3[] bridgePtsScratch = new Vector3[8];

        static readonly List<Vector3> slashPosScratch = new List<Vector3>(256);
        static readonly List<Vector3> slashNrmScratch = new List<Vector3>(256);
        static readonly List<Vector4> slashTanScratch = new List<Vector4>(256);
        static readonly List<Vector2> slashUv0Scratch = new List<Vector2>(256);
        static readonly List<Vector2> slashUv1Scratch = new List<Vector2>(256);
        static readonly List<Color> slashColScratch = new List<Color>(256);
        static readonly List<int> slashTriScratch = new List<int>(512);

        static void RebuildSplitBridgeMesh(BodySplitInstance sp, SplitSeam seam, float gap01)
        {
            var mesh = seam.BridgeMesh;
            if (gap01 <= 0.05f) { if (mesh.vertexCount > 0) mesh.Clear(true); return; }

            var negSeg = sp.Segments[seam.NegSegIdx];
            var posSeg = sp.Segments[seam.PosSegIdx];
            var loop = seam.PrimaryLoop;
            const int strandCount = 5;
            const int segsPerStrand = 7;

            bridgeVerts.Clear();
            bridgeNrms.Clear();
            bridgeUvs.Clear();
            bridgeCols.Clear();
            bridgeTris.Clear();

            Vector3 negLocalShift = Quaternion.Inverse(negSeg.BaseRot) * (seam.PlaneOrigin - negSeg.BaseOrigin);
            Vector3 posLocalShift = Quaternion.Inverse(posSeg.BaseRot) * (seam.PlaneOrigin - posSeg.BaseOrigin);

            for (int k = 0; k < strandCount; k++)
            {
                float u = (k + 0.35f) / strandCount;
                SampleClosedLoop(loop, u, seam.LoopPlaneNormal, out var lPos, out var lTan, out var lOut);
                Vector3 pA = sp.Root.transform.InverseTransformPoint(negSeg.Root.transform.TransformPoint(negLocalShift + lPos + lOut * 0.008f));
                Vector3 pB = sp.Root.transform.InverseTransformPoint(posSeg.Root.transform.TransformPoint(posLocalShift + lPos + lOut * 0.008f));
                Vector3 span = pB - pA;
                float len = span.magnitude;
                if (len < 0.03f) continue;

                Vector3 chordDir = span / len;
                Vector3 orthoA = Vector3.Cross(chordDir, lOut);
                if (orthoA.sqrMagnitude < 1e-4f) orthoA = Vector3.Cross(chordDir, Vector3.right);
                orthoA.Normalize();
                Vector3 orthoB = Vector3.Cross(chordDir, orthoA).normalized;

                float goldMix = (k % 3 == 0) ? 0.55f : 0.08f;
                float jitterAmp = Mathf.Min(0.038f, len * 0.11f);
                float baseHalfW = 0.010f;

                for (int i = 0; i <= segsPerStrand; i++)
                {
                    float t = i / (float)segsPerStrand;
                    float env = Mathf.Sin(t * Mathf.PI);
                    float wA = Mathf.Sin(t * 7.5f + sp.Phase * 9.0f + k * 2.1f) * jitterAmp * env;
                    float wB = Mathf.Cos(t * 5.2f - sp.Phase * 7.5f + k * 3.7f) * jitterAmp * 0.7f * env;
                    bridgePtsScratch[i] = Vector3.Lerp(pA, pB, t) + orthoA * wA + orthoB * wB;
                }

                for (int plane = 0; plane < 2; plane++)
                {
                    Vector3 sideAxis = plane == 0 ? orthoA : orthoB;
                    Vector3 faceNrm = plane == 0 ? orthoB : orthoA;
                    int baseV = bridgeVerts.Count;
                    for (int i = 0; i <= segsPerStrand; i++)
                    {
                        float t = i / (float)segsPerStrand;
                        float widthScale = Mathf.Lerp(1.15f, 0.52f, Mathf.Sin(t * Mathf.PI));
                        float midFade = Mathf.Lerp(0.88f, 0.36f, Mathf.Sin(t * Mathf.PI)) * gap01;
                        Vector3 w = sideAxis * (baseHalfW * widthScale);
                        Color c = new Color(goldMix, 1f, 1f, midFade);

                        bridgeVerts.Add(bridgePtsScratch[i] - w); bridgeNrms.Add(faceNrm); bridgeUvs.Add(new Vector2(0.08f, 0.5f)); bridgeCols.Add(c);
                        bridgeVerts.Add(bridgePtsScratch[i] + w); bridgeNrms.Add(faceNrm); bridgeUvs.Add(new Vector2(0.92f, 0.5f)); bridgeCols.Add(c);
                    }
                    for (int i = 0; i < segsPerStrand; i++)
                    {
                        int r0 = baseV + i * 2, r1 = baseV + (i + 1) * 2;
                        bridgeTris.Add(r0); bridgeTris.Add(r0 + 1); bridgeTris.Add(r1 + 1);
                        bridgeTris.Add(r0); bridgeTris.Add(r1 + 1); bridgeTris.Add(r1);
                    }
                }
            }

            BrunoZipperVfx.ApplyMeshData(mesh, bridgeVerts, bridgeNrms, null, bridgeUvs, null, bridgeCols, bridgeTris);
        }

        static void BuildSplitHalfRim(
            List<List<Vector3>> loops, Vector3 localOffset, Vector3 planeNormal, float sideSign,
            float baseToothScale, float baseTapeW, Mesh teethMesh, Mesh tapeMesh)
        {
            var tPos = new List<Vector3>(1024);
            var tNrm = new List<Vector3>(1024);
            var tUv0 = new List<Vector2>(1024);
            var tCol = new List<Color>(1024);
            var tTri = new List<int>(2048);

            var cPos = new List<Vector3>(256);
            var cNrm = new List<Vector3>(256);
            var cTan = new List<Vector4>(256);
            var cUv0 = new List<Vector2>(256);
            var cUv1 = new List<Vector2>(256);
            var cCol = new List<Color>(256);
            var cTri = new List<int>(512);

            for (int li = 0; li < loops.Count; li++)
            {
                var loop = loops[li];
                int n = loop.Count;
                if (n < 6) continue;

                float toothScale = li == 0 ? baseToothScale : baseToothScale * 0.72f;
                float tapeW = li == 0 ? baseTapeW : baseTapeW * 0.72f;
                float outClear = 0.011f * toothScale;

                int tapeBase = cPos.Count;
                float arc = 0f;
                for (int i = 0; i <= n; i++)
                {
                    int idx = i % n, prevIdx = (idx - 1 + n) % n, nextIdx = (idx + 1) % n;
                    Vector3 p = loop[idx] + localOffset;
                    if (i > 0) arc += Vector3.Distance(loop[prevIdx], loop[idx]);
                    Vector3 tan = (loop[nextIdx] - loop[prevIdx]).normalized;
                    Vector3 outN = Vector3.Cross(planeNormal, tan).normalized;
                    Vector4 tan4 = new Vector4(tan.x, tan.y, tan.z, 1f);

                    cPos.Add(p + outN * outClear);
                    cNrm.Add(outN); cTan.Add(tan4); cUv0.Add(new Vector2(arc, 0f)); cUv1.Add(new Vector2(1f, 0f)); cCol.Add(Color.white);
                    cPos.Add(p + outN * (outClear * 0.85f) + planeNormal * (sideSign * tapeW));
                    cNrm.Add(outN); cTan.Add(tan4); cUv0.Add(new Vector2(arc, 1f)); cUv1.Add(new Vector2(1f, 0f)); cCol.Add(Color.white);
                }
                for (int i = 0; i < n; i++)
                {
                    int r0 = tapeBase + i * 2, r1 = tapeBase + (i + 1) * 2;
                    Vector3 hintN = cNrm[r0];
                    BrunoZipperVfx.AddTriOutward(cTri, cPos, r0, r1, r1 + 1, hintN);
                    BrunoZipperVfx.AddTriOutward(cTri, cPos, r0, r1 + 1, r0 + 1, hintN);
                }

                float perim = LoopPerimeter(loop);
                float pitch = 0.068f * toothScale;
                float tSize = 0.082f * toothScale;
                int count = Mathf.Clamp(Mathf.FloorToInt(perim / pitch), 10, 96);
                float stagger = sideSign > 0f ? 0.5f : 0f;

                for (int ti = 0; ti < count; ti++)
                {
                    float u = ((ti + 0.5f + stagger) / count) % 1f;
                    SampleClosedLoop(loop, u, planeNormal, out var lPos, out _, out var lOut);
                    Vector3 toothInwardX = -sideSign * planeNormal;
                    Vector3 toothUpY = lOut;
                    Vector3 toothSeamZ = Vector3.Cross(toothInwardX, toothUpY).normalized;
                    Vector3 origin = lPos + localOffset + lOut * (outClear + 0.002f) + planeNormal * (sideSign * 0.022f * toothScale);
                    BrunoZipperVfx.StampTooth(tPos, tNrm, tUv0, tCol, tTri, origin, toothInwardX, toothUpY, toothSeamZ, tSize, u, 1f);
                }
            }

            BrunoZipperVfx.ApplyMeshData(teethMesh, tPos, tNrm, null, tUv0, null, tCol, tTri);
            BrunoZipperVfx.ApplyMeshData(tapeMesh, cPos, cNrm, cTan, cUv0, cUv1, cCol, cTri);
        }

        static void RebuildSlashMeshes(BodySlashInstance inst)
        {
            var spine = inst.Spine;
            int n = spine.Count;
            if (n < 2) return;

            bool firstBuild = !inst.MeshesInitialized;
            float totalArc = Mathf.Max(0.05f, spine[n - 1].ArcM);
            float ts = inst.ToothScale;
            float outClear = inst.OutClearance > 0f ? inst.OutClearance : 0.015f;
            const float startU = 0.06f;
            float openFrontU = inst.OpenFrontU;
            float openSpanU = Mathf.Max(0.06f, openFrontU - startU);
            float mouthHalfLenM = Mathf.Max(0.06f, totalArc * openSpanU * 0.5f);

            float openAmp = Mathf.Clamp01((openFrontU - startU - 0.03f) / 0.10f);
            float fDen = Mathf.Min(0.30f, openSpanU * 0.45f);
            float bDen = Mathf.Min(0.26f, openSpanU * 0.42f);
            for (int i = 0; i < n; i++)
            {
                float u = spine[i].U;
                if (openAmp <= 0.001f || u < startU || u > openFrontU) spine[i].HalfWidth = 0f;
                else
                {
                    float fT = Mathf.Clamp01((openFrontU - u) / fDen);
                    float bT = Mathf.Clamp01((u - startU) / bDen);
                    spine[i].HalfWidth = inst.MaxHalfWidth * openAmp * (fT * fT * (3f - 2f * fT)) * (bT * bT * (3f - 2f * bT));
                }
            }

            // 1. Void mesh (fixed topology: only positions/UVs/colors change after first build)
            var vPos = slashPosScratch; vPos.Clear();
            var vNrm = slashNrmScratch; vNrm.Clear();
            var vTan = slashTanScratch; vTan.Clear();
            var vUv0 = slashUv0Scratch; vUv0.Clear();
            var vUv1 = slashUv1Scratch; vUv1.Clear();
            var vCol = slashColScratch; vCol.Clear();
            var vTri = slashTriScratch; vTri.Clear();

            for (int i = 0; i < n; i++)
            {
                var s = spine[i];
                float hw = s.HalfWidth;
                float effHw = hw > 0.002f ? hw + 0.014f * ts : 0f;
                float edgeFade = hw > 0.003f ? Mathf.Clamp01(hw / Mathf.Max(0.015f, inst.MaxHalfWidth * 0.16f)) : 0f;
                float mx = Mathf.Clamp(((s.U - startU) / openSpanU) * 2f - 1f, -1f, 1f);
                Vector3 basePos = s.Pos + s.OutNormal * outClear;
                Vector4 tan4 = firstBuild ? new Vector4(s.Tangent.x, s.Tangent.y, s.Tangent.z, 1f) : default;
                Vector2 uv1Val = new Vector2(mouthHalfLenM, Mathf.Max(0.015f, effHw));
                Color colVal = new Color(Mathf.Max(0.03f, inst.MaxHalfWidth), 0f, s.U, edgeFade);

                for (int k = 0; k < 3; k++)
                {
                    float side = k - 1f;
                    vPos.Add(basePos + s.SideAxis * (side * effHw));
                    if (firstBuild) { vNrm.Add(s.OutNormal); vTan.Add(tan4); }
                    vUv0.Add(new Vector2(mx, side));
                    vUv1.Add(uv1Val);
                    vCol.Add(colVal);
                }
                if (firstBuild && i + 1 < n)
                {
                    int b0 = i * 3, b1 = (i + 1) * 3;
                    vTri.Add(b0); vTri.Add(b1); vTri.Add(b1 + 1);
                    vTri.Add(b0); vTri.Add(b1 + 1); vTri.Add(b0 + 1);
                    vTri.Add(b0 + 1); vTri.Add(b1 + 1); vTri.Add(b1 + 2);
                    vTri.Add(b0 + 1); vTri.Add(b1 + 2); vTri.Add(b0 + 2);
                }
            }
            if (firstBuild)
            {
                BrunoZipperVfx.ApplyMeshData(inst.VoidMesh, vPos, vNrm, vTan, vUv0, vUv1, vCol, vTri);
            }
            else
            {
                inst.VoidMesh.SetVertices(vPos);
                inst.VoidMesh.SetUVs(0, vUv0);
                inst.VoidMesh.SetUVs(1, vUv1);
                inst.VoidMesh.SetColors(vCol);
            }

            // 2. Tape mesh (fixed topology/normals/UVs/colors: only positions change after first build)
            vPos.Clear();
            if (firstBuild) { vNrm.Clear(); vTan.Clear(); vUv0.Clear(); vUv1.Clear(); vCol.Clear(); vTri.Clear(); }
            float tapeW = inst.TapeWidth * ts;
            float shankHalf = 0.038f * ts;
            float tailPad = 0.14f * ts, headPad = 0.10f * ts;
            float invOpenShankDen = 1f / (0.03f * ts);

            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                int baseOff = vPos.Count;

                void PushRow(Vector3 pos, Vector3 outN, Vector3 tan, Vector3 sideAxis, float jawOut, float arcM, float endDist)
                {
                    vPos.Add(pos + outN * (outClear + 0.002f) + sideAxis * (side * jawOut));
                    vPos.Add(pos + outN * (outClear + 0.001f) + sideAxis * (side * (jawOut + tapeW)));
                    if (firstBuild)
                    {
                        Vector4 tan4 = new Vector4(tan.x, tan.y, tan.z, 1f);
                        vNrm.Add(outN); vTan.Add(tan4); vUv0.Add(new Vector2(arcM, 0f)); vUv1.Add(new Vector2(endDist, 0f)); vCol.Add(Color.white);
                        vNrm.Add(outN); vTan.Add(tan4); vUv0.Add(new Vector2(arcM, 1f)); vUv1.Add(new Vector2(endDist, 0f)); vCol.Add(Color.white);
                    }
                }

                var s0 = spine[0];
                PushRow(s0.Pos - s0.Tangent * tailPad, s0.OutNormal, s0.Tangent, s0.SideAxis, 0f, -tailPad, 0f);
                for (int i = 0; i < n; i++)
                {
                    var s = spine[i];
                    float openShank = Mathf.Clamp01(s.HalfWidth * invOpenShankDen);
                    PushRow(s.Pos, s.OutNormal, s.Tangent, s.SideAxis, s.HalfWidth + shankHalf * openShank, s.ArcM, Mathf.Min(s.ArcM + tailPad, (totalArc - s.ArcM) + headPad));
                }
                var sL = spine[n - 1];
                PushRow(sL.Pos + sL.Tangent * headPad, sL.OutNormal, sL.Tangent, sL.SideAxis, 0f, totalArc + headPad, 0f);

                if (firstBuild)
                {
                    int rows = n + 2;
                    for (int i = 0; i + 1 < rows; i++)
                    {
                        int r0 = baseOff + i * 2, r1 = baseOff + (i + 1) * 2;
                        Vector3 hintN = spine[Mathf.Clamp(i, 0, n - 1)].OutNormal;
                        BrunoZipperVfx.AddTriOutward(vTri, vPos, r0, r1, r1 + 1, hintN);
                        BrunoZipperVfx.AddTriOutward(vTri, vPos, r0, r1 + 1, r0 + 1, hintN);
                    }
                }
            }
            if (firstBuild)
                BrunoZipperVfx.ApplyMeshData(inst.TapeMesh, vPos, vNrm, vTan, vUv0, vUv1, vCol, vTri);
            else
                inst.TapeMesh.SetVertices(vPos);

            // 3. Teeth mesh (fixed tooth count/UVs/colors/triangles: stamp in-place on subsequent updates)
            float pitch = 0.068f * ts, tSize = 0.080f * ts;
            float startGuard = 0.10f * ts, endGuard = 0.05f * ts;
            int countPerSide = Mathf.Clamp(Mathf.FloorToInt(totalArc / pitch), 6, 90);
            int toothVertCount = BrunoZipperVfx.ToothTemplateVertexCount;
            float invShiftDen = 1f / (0.04f * ts);

            if (firstBuild)
            {
                int estVerts = countPerSide * 2 * Mathf.Max(8, toothVertCount);
                inst.TeethPos = new List<Vector3>(estVerts);
                inst.TeethNrm = new List<Vector3>(estVerts);
                vUv0.Clear(); vCol.Clear(); vTri.Clear();
            }

            int toothIdx = 0;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                float stagger = sideIdx == 0 ? 0f : 0.5f;
                int hintCur = 0, hintPrev = 0, hintNext = 0;
                for (int ti = 0; ti < countPerSide; ti++)
                {
                    float arc = (ti + 0.5f + stagger) * pitch;
                    if (arc < startGuard || arc > totalArc - endGuard) continue;
                    SampleSlashAtArcHint(spine, arc, ref hintCur, out var cur);
                    SampleSlashAtArcHint(spine, Mathf.Max(0f, arc - pitch * 0.5f), ref hintPrev, out var prevS);
                    SampleSlashAtArcHint(spine, Mathf.Min(totalArc, arc + pitch * 0.5f), ref hintNext, out var nextS);

                    Vector3 pPrev = prevS.Pos + prevS.SideAxis * (side * prevS.HalfWidth);
                    Vector3 pNext = nextS.Pos + nextS.SideAxis * (side * nextS.HalfWidth);
                    Vector3 jawTan = (pNext - pPrev).sqrMagnitude > 1e-6f ? (pNext - pPrev).normalized : cur.Tangent;
                    Vector3 jawSide = Vector3.Cross(cur.OutNormal, jawTan).normalized;
                    Vector3 toothInwardX = -side * jawSide;
                    Vector3 toothUpY = cur.OutNormal;
                    Vector3 toothSeamZ = Vector3.Cross(toothInwardX, toothUpY).normalized;

                    float shift = Mathf.Lerp(0.008f, 0.032f, Mathf.Clamp01(cur.HalfWidth * invShiftDen)) * ts;
                    Vector3 origin = cur.Pos + cur.SideAxis * (side * (cur.HalfWidth + shift)) + cur.OutNormal * (outClear + 0.003f);
                    if (firstBuild)
                        BrunoZipperVfx.StampTooth(inst.TeethPos, inst.TeethNrm, vUv0, vCol, vTri, origin, toothInwardX, toothUpY, toothSeamZ, tSize, cur.U, 1f);
                    else
                        BrunoZipperVfx.StampToothInPlace(inst.TeethPos, inst.TeethNrm, toothIdx * toothVertCount, origin, toothInwardX, toothUpY, toothSeamZ, tSize);
                    toothIdx++;
                }
            }
            if (firstBuild)
            {
                BrunoZipperVfx.ApplyMeshData(inst.TeethMesh, inst.TeethPos, inst.TeethNrm, null, vUv0, null, vCol, vTri);
                var bot = spine[0];
                inst.BottomStopTr.localScale = Vector3.one * ts;
                inst.BottomStopTr.localPosition = bot.Pos + bot.OutNormal * (outClear + 0.002f);
                inst.BottomStopTr.localRotation = Quaternion.LookRotation(bot.Tangent, bot.OutNormal);

                var top = spine[n - 1];
                inst.TopStopTr.localScale = Vector3.one * ts;
                inst.TopStopTr.localPosition = top.Pos + top.OutNormal * (outClear + 0.002f);
                inst.TopStopTr.localRotation = Quaternion.LookRotation(top.Tangent, top.OutNormal);

                inst.MeshesInitialized = true;
            }
            else if (inst.TeethPos != null && inst.TeethPos.Count > 0)
            {
                inst.TeethMesh.SetVertices(inst.TeethPos);
                inst.TeethMesh.SetNormals(inst.TeethNrm);
            }

            SampleSlashAtArc(spine, openFrontU * totalArc, out var head);
            inst.SliderTr.localScale = Vector3.one * (ts * 0.86f);
            inst.SliderTr.localPosition = head.Pos + head.OutNormal * (outClear + 0.004f);
            inst.SliderTr.localRotation = Quaternion.LookRotation(head.Tangent, head.OutNormal) * Quaternion.Euler(18f, 0f, 0f);

            UpdateSlashBlocks(inst);
        }

        static void UpdateSlashBlocks(BodySlashInstance inst)
        {
            inst.VoidBlock.SetFloat(IdSliderU, inst.OpenFrontU);
            inst.VoidBlock.SetFloat(IdFlashIntensity, 0.55f);
            inst.VoidBlock.SetFloat(IdAlpha, inst.Alpha);
            inst.VoidBlock.SetFloat(IdPhase, inst.Phase);
            inst.VoidRenderer.SetPropertyBlock(inst.VoidBlock);

            inst.TapeBlock.SetFloat(IdAlpha, inst.Alpha);
            inst.TapeBlock.SetFloat(IdPhase, inst.Phase);
            inst.TapeRenderer.SetPropertyBlock(inst.TapeBlock);

            inst.MetalBlock.SetFloat(IdSliderU, inst.OpenFrontU);
            inst.MetalBlock.SetFloat(IdFlashIntensity, 0.25f);
            inst.MetalBlock.SetFloat(IdAlpha, inst.Alpha);
            inst.TeethRenderer.SetPropertyBlock(inst.MetalBlock);
            inst.SliderRenderer.SetPropertyBlock(inst.MetalBlock);
            inst.BottomStopRenderer.SetPropertyBlock(inst.MetalBlock);
            inst.TopStopRenderer.SetPropertyBlock(inst.MetalBlock);
        }

        static List<Vector3> ResampleClosedLoop(List<Vector3> raw, int targetCount, int smoothPasses)
        {
            int n = raw.Count;
            if (n < 3) return new List<Vector3>(raw);

            var cum = new float[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + Vector3.Distance(raw[i], raw[(i + 1) % n]);
            float total = cum[n];
            if (total < 1e-4f) return new List<Vector3>(raw);

            var pts = new List<Vector3>(targetCount);
            int seg = 0;
            for (int k = 0; k < targetCount; k++)
            {
                float d = (k / (float)targetCount) * total;
                while (seg + 1 < n && cum[seg + 1] < d) seg++;
                float t = Mathf.Clamp01((d - cum[seg]) / Mathf.Max(1e-5f, cum[seg + 1] - cum[seg]));
                pts.Add(Vector3.Lerp(raw[seg], raw[(seg + 1) % n], t));
            }

            var buf = new Vector3[targetCount];
            for (int pass = 0; pass < smoothPasses; pass++)
            {
                for (int i = 0; i < targetCount; i++)
                    buf[i] = pts[(i - 1 + targetCount) % targetCount] * 0.22f + pts[i] * 0.56f + pts[(i + 1) % targetCount] * 0.22f;
                for (int i = 0; i < targetCount; i++) pts[i] = buf[i];
            }
            return pts;
        }

        static float LoopPerimeter(List<Vector3> loop)
        {
            float sum = 0f;
            int n = loop.Count;
            for (int i = 0; i < n; i++) sum += Vector3.Distance(loop[i], loop[(i + 1) % n]);
            return sum;
        }

        static int FindFrontLoopIndex(List<Vector3> loop, Vector3 planeNormal, Vector3 frontDir)
        {
            int n = loop.Count, best = 0;
            float bestDot = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = (loop[(i + 1) % n] - loop[(i - 1 + n) % n]).normalized;
                Vector3 outN = Vector3.Cross(planeNormal, tan).normalized;
                float d = Vector3.Dot(outN, frontDir);
                if (d > bestDot) { bestDot = d; best = i; }
            }
            return best;
        }

        static void SampleClosedLoop(List<Vector3> loop, float u01, Vector3 planeNormal, out Vector3 pos, out Vector3 tangent, out Vector3 outward)
        {
            int n = loop.Count;
            float f = Mathf.Repeat(u01, 1f) * n;
            int i0 = Mathf.FloorToInt(f) % n, i1 = (i0 + 1) % n;
            float t = f - Mathf.Floor(f);
            pos = Vector3.Lerp(loop[i0], loop[i1], t);

            Vector3 t0 = (loop[(i0 + 1) % n] - loop[(i0 - 1 + n) % n]).normalized;
            Vector3 t1 = (loop[(i1 + 1) % n] - loop[(i1 - 1 + n) % n]).normalized;
            tangent = Vector3.Slerp(t0, t1, t).normalized;
            outward = Vector3.Cross(planeNormal, tangent).normalized;
        }

        static void SampleSlashAtArc(List<SlashSample> spine, float arc, out SlashSample res)
        {
            int n = spine.Count;
            if (arc <= spine[0].ArcM) { res = spine[0]; return; }
            if (arc >= spine[n - 1].ArcM) { res = spine[n - 1]; return; }
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (spine[mid].ArcM <= arc) lo = mid;
                else hi = mid;
            }
            var a = spine[lo];
            var b = spine[hi];
            float t = Mathf.Clamp01((arc - a.ArcM) / Mathf.Max(1e-5f, b.ArcM - a.ArcM));
            res = new SlashSample
            {
                Pos = Vector3.Lerp(a.Pos, b.Pos, t),
                OutNormal = Vector3.Slerp(a.OutNormal, b.OutNormal, t).normalized,
                Tangent = Vector3.Slerp(a.Tangent, b.Tangent, t).normalized,
                SideAxis = Vector3.Slerp(a.SideAxis, b.SideAxis, t).normalized,
                ArcM = arc,
                U = Mathf.Lerp(a.U, b.U, t),
                HalfWidth = Mathf.Lerp(a.HalfWidth, b.HalfWidth, t),
            };
        }

        struct SlashSampleVal
        {
            public Vector3 Pos;
            public Vector3 OutNormal;
            public Vector3 Tangent;
            public Vector3 SideAxis;
            public float U;
            public float HalfWidth;
        }

        static void SampleSlashAtArcHint(List<SlashSample> spine, float arc, ref int hintIdx, out SlashSampleVal res)
        {
            int n = spine.Count;
            if (arc <= spine[0].ArcM)
            {
                hintIdx = 0;
                var s = spine[0];
                res = new SlashSampleVal { Pos = s.Pos, OutNormal = s.OutNormal, Tangent = s.Tangent, SideAxis = s.SideAxis, U = s.U, HalfWidth = s.HalfWidth };
                return;
            }
            if (arc >= spine[n - 1].ArcM)
            {
                hintIdx = n - 2;
                var s = spine[n - 1];
                res = new SlashSampleVal { Pos = s.Pos, OutNormal = s.OutNormal, Tangent = s.Tangent, SideAxis = s.SideAxis, U = s.U, HalfWidth = s.HalfWidth };
                return;
            }
            int i = hintIdx;
            if (i < 0 || i >= n - 1 || spine[i].ArcM > arc) i = 0;
            while (i + 1 < n - 1 && spine[i + 1].ArcM < arc) i++;
            hintIdx = i;
            var a = spine[i];
            var b = spine[i + 1];
            float t = Mathf.Clamp01((arc - a.ArcM) / Mathf.Max(1e-5f, b.ArcM - a.ArcM));
            res = new SlashSampleVal
            {
                Pos = Vector3.LerpUnclamped(a.Pos, b.Pos, t),
                OutNormal = Vector3.LerpUnclamped(a.OutNormal, b.OutNormal, t).normalized,
                Tangent = Vector3.LerpUnclamped(a.Tangent, b.Tangent, t).normalized,
                SideAxis = Vector3.LerpUnclamped(a.SideAxis, b.SideAxis, t).normalized,
                U = Mathf.LerpUnclamped(a.U, b.U, t),
                HalfWidth = Mathf.LerpUnclamped(a.HalfWidth, b.HalfWidth, t),
            };
        }

        public void SetSplitFollow(BodyZipperHandle handle, Transform followTarget, Quaternion? followRotation = null)
        {
            var sp = FindSplit(handle);
            if (sp == null || followTarget == null) return;
            sp.FollowTarget = followTarget;
            sp.SpawnRootPos = followTarget.position;
            sp.HasFollowRotation = followRotation.HasValue;
            if (followRotation.HasValue) sp.FollowRotation = followRotation.Value;
            SyncSplitFollowRoot(sp);
        }

        public void SyncSplitFollow(BodyZipperHandle handle)
        {
            var sp = FindSplit(handle);
            if (sp != null) SyncSplitFollowRoot(sp);
        }

        static void SyncSplitFollowRoot(BodySplitInstance sp)
        {
            if (sp == null || sp.Root == null || sp.FollowTarget == null) return;
            if (sp.IsLocalAnchored)
            {
                sp.Root.transform.SetPositionAndRotation(
                    sp.FollowTarget.position,
                    sp.HasFollowRotation ? sp.FollowRotation : sp.FollowTarget.rotation);
            }
            else
            {
                sp.Root.transform.position = sp.FollowTarget.position - sp.SpawnRootPos;
            }
        }

        public bool HasSplit(BodyZipperHandle handle) => FindSplit(handle) != null;

        public void SetSplitVisible(BodyZipperHandle handle, bool visible)
        {
            var sp = FindSplit(handle);
            if (sp == null) return;
            sp.Active = visible;
            if (sp.Root != null && sp.Root.activeSelf != visible)
                sp.Root.SetActive(visible);
        }

        public void RemoveSplit(BodyZipperHandle handle)
        {
            if (!handle.IsValid) return;
            for (int i = splits.Count - 1; i >= 0; i--)
            {
                if (splits[i].Id == handle.Id)
                {
                    DisposeSplit(splits[i]);
                    splits.RemoveAt(i);
                    return;
                }
            }
        }

        BodySlashInstance FindSlash(BodyZipperHandle handle)
        {
            if (!handle.IsValid) return null;
            for (int i = 0; i < slashes.Count; i++)
                if (slashes[i].Id == handle.Id) return slashes[i];
            return null;
        }

        public void SetSlashVisible(BodyZipperHandle handle, bool visible)
        {
            var sl = FindSlash(handle);
            if (sl != null && sl.Root != null && sl.Root.activeSelf != visible)
                sl.Root.SetActive(visible);
        }

        public void SetSlashOpenFront(BodyZipperHandle handle, float openFrontU, float alpha = 1f)
        {
            var sl = FindSlash(handle);
            if (sl == null) return;
            float clampedU = Mathf.Clamp(openFrontU, 0.08f, 0.94f);
            float clampedA = Mathf.Clamp01(alpha);
            bool rebuild = Mathf.Abs(sl.OpenFrontU - clampedU) > 0.008f;
            sl.OpenFrontU = clampedU;
            sl.Alpha = clampedA;
            if (rebuild) RebuildSlashMeshes(sl);
            UpdateSlashBlocks(sl);
        }

        public void RemoveSlash(BodyZipperHandle handle)
        {
            if (!handle.IsValid) return;
            for (int i = slashes.Count - 1; i >= 0; i--)
            {
                if (slashes[i].Id == handle.Id)
                {
                    DisposeSlash(slashes[i]);
                    slashes.RemoveAt(i);
                    return;
                }
            }
        }
    }
}
