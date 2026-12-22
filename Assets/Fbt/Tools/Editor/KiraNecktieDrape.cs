using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic gravity + chest-contour drape baker for JoJo ASBR Yoshikage Kira
    /// (<c>kira.fbx</c>, <c>kira_kosaku.fbx</c>) necktie chains (<c>necktie 01..03</c>).
    /// ASBR's bind pose angles the tie ~48° outward for runtime cloth physics and leaves gameplay
    /// animation clips static at bind pose while hand-keying cinematic clips (<c>victory</c>,
    /// <c>hha_hit</c>, <c>hha_tie_adjust</c>, <c>btd_*</c>, <c>sha_deploy</c>, etc.).
    /// Baking gravity-draped rotation curves into static-tie clips at import time fixes gameplay,
    /// LobbyStagePreview, MatchPodiumStage, and Editor previews with zero runtime cost while
    /// preserving all hand-animated tie clips untouched.
    /// </summary>
    internal static class KiraNecktieDrape
    {
        const float StaticTieThresholdDeg = 1.5f;
        const float TieTipLength = 0.125f;
        const float ChestClearance = 0.005f; // tie back-face is +4..5 mm in +Y; keeps back just outside shirt
        const float SimDt = 1f / 60f;
        const float ProfileXMin = -0.18f;
        const float ProfileXStep = 0.02f;
        const int ProfileBins = 28; // [-0.18 .. +0.38] along spine2 +X (down torso)

        // Fallback chest front profile (spine2 +Y) if SMR/mesh is unavailable.
        static readonly float[] FallbackChestProfile =
        {
            0.128f, 0.130f, 0.132f, 0.135f, 0.140f, 0.146f, 0.152f, 0.154f,
            0.154f, 0.152f, 0.149f, 0.146f, 0.143f, 0.140f, 0.138f, 0.136f,
            0.134f, 0.131f, 0.129f, 0.126f, 0.123f, 0.120f, 0.117f, 0.115f,
            0.114f, 0.113f, 0.112f, 0.110f,
        };

        sealed class RigCache
        {
            public int RootId;
            public Transform Spine;
            public Transform Spine1;
            public Transform Spine2;
            public Transform Tie1;
            public Transform Tie2;
            public Transform Tie3;
            public Transform[] Spine2Chain; // root child -> ... -> spine2
            public int SpineIdxInChain;
            public int Spine1IdxInChain;
            public string[] Spine2ChainPaths;
            public string Tie1Path;
            public string Tie2Path;
            public string Tie3Path;
            public float L1;
            public float L2;
            public float L3;
            public Quaternion RestQ1;
            public Quaternion RestQ2;
            public Quaternion RestQ3;
            public float[] ChestProfile;
            public float Spine1FrontY;
            public float SpineFrontY;
        }

        struct BoneCurves
        {
            public AnimationCurve Px, Py, Pz;
            public AnimationCurve Rx, Ry, Rz, Rw;
            public AnimationCurve Sx, Sy, Sz;
            public Vector3 DefPos;
            public Quaternion DefRot;
            public Vector3 DefScale;

            public void Eval(float t, out Vector3 pos, out Quaternion rot, out Vector3 scale)
            {
                pos = (Px != null && Py != null && Pz != null)
                    ? new Vector3(Px.Evaluate(t), Py.Evaluate(t), Pz.Evaluate(t))
                    : DefPos;
                if (Rx != null && Ry != null && Rz != null && Rw != null)
                {
                    var q = new Quaternion(Rx.Evaluate(t), Ry.Evaluate(t), Rz.Evaluate(t), Rw.Evaluate(t));
                    float magSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                    rot = magSq > 1e-8f ? Quaternion.Normalize(q) : DefRot;
                }
                else
                {
                    rot = DefRot;
                }
                scale = (Sx != null && Sy != null && Sz != null)
                    ? new Vector3(Sx.Evaluate(t), Sy.Evaluate(t), Sz.Evaluate(t))
                    : DefScale;
            }
        }

        static RigCache cachedRig;

        public static bool DrapeStaticNecktieClip(GameObject root, AnimationClip clip)
        {
            if (root == null || clip == null) return false;
            var rig = ResolveRig(root);
            if (rig == null) return false;

            if (!IsTieStaticAtRest(clip, rig))
                return false;

            var chainCurves = BindChainCurves(clip, rig);
            var tie1PosCurves = BindBoneCurves(clip, rig.Tie1Path, rig.Tie1);

            float dur = clip.length;
            float fps = clip.frameRate > 1f ? clip.frameRate : 30f;
            bool loop = clip.isLooping || clip.wrapMode == WrapMode.Loop;
            int outKeys = Mathf.Max(2, Mathf.RoundToInt(dur * fps) + 1);
            var outTimes = new float[outKeys];
            for (int i = 0; i < outKeys; i++)
                outTimes[i] = i == outKeys - 1 ? dur : Mathf.Min(dur, i / fps);

            int simStepsPerLoop = Mathf.Max(1, Mathf.CeilToInt(dur / SimDt));
            float stepDt = dur > 1e-4f ? dur / simStepsPerLoop : SimDt;
            int warmupSteps = loop ? simStepsPerLoop * 2 : 0;

            var q1Out = new Quaternion[outKeys];
            var q2Out = new Quaternion[outKeys];
            var q3Out = new Quaternion[outKeys];

            // Evaluate frame 0 torso pose and seed tie at its static gravity-draped equilibrium.
            EvalTorsoFrame(0f, rig, chainCurves, tie1PosCurves, out var mS2_0, out var mS1_0, out var mSp_0, out var p1_0);
            SolveEquilibrium(rig, mS2_0, mS1_0, mSp_0, p1_0, out var p2, out var p3, out var p4);
            Vector3 prev2 = p2, prev3 = p3, prev4 = p4;

            // Warm up looping clips so start/end velocities and deflections match periodically.
            for (int s = 1; s <= warmupSteps; s++)
            {
                float t = ((s % simStepsPerLoop) / (float)simStepsPerLoop) * dur;
                EvalTorsoFrame(t, rig, chainCurves, tie1PosCurves, out var mS2, out var mS1, out var mSp, out var p1);
                StepVerlet(rig, mS2, mS1, mSp, p1, stepDt, ref p2, ref p3, ref p4, ref prev2, ref prev3, ref prev4);
            }

            // Record output keyframes by stepping substeps between consecutive output times.
            float curT = 0f;
            for (int k = 0; k < outKeys; k++)
            {
                float targetT = outTimes[k];
                if (k == 0)
                {
                    EvalTorsoFrame(0f, rig, chainCurves, tie1PosCurves, out var mS2, out var mS1, out var mSp, out var p1);
                    if (loop)
                    {
                        ConstrainChain(rig, mS2, mS1, mSp, p1, ref p2, ref p3, ref p4);
                    }
                    else
                    {
                        SolveEquilibrium(rig, mS2, mS1, mSp, p1, out p2, out p3, out p4);
                        prev2 = p2; prev3 = p3; prev4 = p4;
                    }
                    ExtractLocalRotations(mS2, p1, p2, p3, p4, out q1Out[0], out q2Out[0], out q3Out[0]);
                }
                else
                {
                    float span = targetT - curT;
                    int sub = Mathf.Max(1, Mathf.CeilToInt(span / SimDt));
                    float subDt = span / sub;
                    Matrix4x4 mS2 = default;
                    Vector3 p1 = default;
                    for (int s = 1; s <= sub; s++)
                    {
                        float st = curT + subDt * s;
                        EvalTorsoFrame(st, rig, chainCurves, tie1PosCurves, out mS2, out var mS1, out var mSp, out p1);
                        StepVerlet(rig, mS2, mS1, mSp, p1, subDt, ref p2, ref p3, ref p4, ref prev2, ref prev3, ref prev4);
                    }
                    ExtractLocalRotations(mS2, p1, p2, p3, p4, out q1Out[k], out q2Out[k], out q3Out[k]);
                    curT = targetT;
                }
            }

            if (loop && outKeys >= 3)
            {
                CloseLoopSeam(outTimes, q1Out, dur);
                CloseLoopSeam(outTimes, q2Out, dur);
                CloseLoopSeam(outTimes, q3Out, dur);
            }

            WriteRotationCurves(clip, rig.Tie1Path, outTimes, q1Out, loop);
            WriteRotationCurves(clip, rig.Tie2Path, outTimes, q2Out, loop);
            WriteRotationCurves(clip, rig.Tie3Path, outTimes, q3Out, loop);
            return true;
        }

        /// <summary>
        /// Sets the prefab's default un-animated necktie rotations to the equilibrium draped pose so
        /// Inspector/Scene previews without an active clip also drape cleanly (mesh bindposes stay intact).
        /// </summary>
        public static bool ApplyDefaultRestDrape(GameObject root)
        {
            if (root == null) return false;
            var rig = ResolveRig(root);
            if (rig == null) return false;

            Matrix4x4 mS2 = rig.Spine2.localToWorldMatrix;
            Matrix4x4 mS1 = rig.Spine1 != null ? rig.Spine1.localToWorldMatrix : Matrix4x4.identity;
            Matrix4x4 mSp = rig.Spine != null ? rig.Spine.localToWorldMatrix : Matrix4x4.identity;
            Vector3 p1 = rig.Tie1.position;
            SolveEquilibrium(rig, mS2, mS1, mSp, p1, out var p2, out var p3, out var p4);
            ExtractLocalRotations(mS2, p1, p2, p3, p4, out var q1, out var q2, out var q3);
            rig.Tie1.localRotation = q1;
            rig.Tie2.localRotation = q2;
            rig.Tie3.localRotation = q3;
            cachedRig = null;
            return true;
        }

        static RigCache ResolveRig(GameObject root)
        {
            int rootId = root.GetInstanceID();
            if (cachedRig != null && cachedRig.RootId == rootId && cachedRig.Tie1 != null && cachedRig.Spine2 != null)
                return cachedRig;

            Transform spine = null, spine1 = null, spine2 = null;
            Transform tie1 = null, tie2 = null, tie3 = null;
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name;
                if (n.EndsWith("spine", StringComparison.Ordinal)) spine = tr;
                else if (n.EndsWith("spine1", StringComparison.Ordinal)) spine1 = tr;
                else if (n.EndsWith("spine2", StringComparison.Ordinal)) spine2 = tr;
                else if (n.EndsWith("necktie 01", StringComparison.Ordinal)) tie1 = tr;
                else if (n.EndsWith("necktie 02", StringComparison.Ordinal)) tie2 = tr;
                else if (n.EndsWith("necktie 03", StringComparison.Ordinal)) tie3 = tr;
            }
            if (spine2 == null || tie1 == null || tie2 == null || tie3 == null)
                return null;

            var chain = new List<Transform>(10);
            for (var cur = spine2; cur != null && cur != root.transform; cur = cur.parent)
                chain.Add(cur);
            chain.Reverse();

            var chainPaths = new string[chain.Count];
            int spIdx = -1, s1Idx = -1;
            for (int i = 0; i < chain.Count; i++)
            {
                chainPaths[i] = AnimationUtility.CalculateTransformPath(chain[i], root.transform);
                if (chain[i] == spine) spIdx = i;
                else if (chain[i] == spine1) s1Idx = i;
            }

            float l1 = tie2.localPosition.magnitude;
            float l2 = tie3.localPosition.magnitude;
            if (l1 < 0.01f || l2 < 0.01f)
                return null;

            var chestProfile = BuildChestProfile(root, spine, spine1, spine2, tie1, tie2, tie3, out float s1FrontY, out float spFrontY);
            cachedRig = new RigCache
            {
                RootId = rootId,
                Spine = spine,
                Spine1 = spine1,
                Spine2 = spine2,
                Tie1 = tie1,
                Tie2 = tie2,
                Tie3 = tie3,
                Spine2Chain = chain.ToArray(),
                SpineIdxInChain = spIdx,
                Spine1IdxInChain = s1Idx,
                Spine2ChainPaths = chainPaths,
                Tie1Path = AnimationUtility.CalculateTransformPath(tie1, root.transform),
                Tie2Path = AnimationUtility.CalculateTransformPath(tie2, root.transform),
                Tie3Path = AnimationUtility.CalculateTransformPath(tie3, root.transform),
                L1 = l1,
                L2 = l2,
                L3 = TieTipLength,
                RestQ1 = tie1.localRotation,
                RestQ2 = tie2.localRotation,
                RestQ3 = tie3.localRotation,
                ChestProfile = chestProfile,
                Spine1FrontY = s1FrontY,
                SpineFrontY = spFrontY,
            };
            return cachedRig;
        }

        static float[] BuildChestProfile(
            GameObject root,
            Transform sp,
            Transform s1,
            Transform s2,
            Transform t1,
            Transform t2,
            Transform t3,
            out float spine1FrontY,
            out float spineFrontY)
        {
            spine1FrontY = 0.132f;
            spineFrontY = 0.120f;
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer bodySmr = null;
            int bestVerts = 0;
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                int vc = smr.sharedMesh.vertexCount;
                if (vc > bestVerts)
                {
                    bestVerts = vc;
                    bodySmr = smr;
                }
            }
            if (bodySmr == null) return (float[])FallbackChestProfile.Clone();

            var mesh = bodySmr.sharedMesh;
            var bones = bodySmr.bones;
            var bindposes = mesh.bindposes;
            if (bones == null || bindposes == null || bindposes.Length != bones.Length)
                return (float[])FallbackChestProfile.Clone();

            int isp = sp != null ? Array.IndexOf(bones, sp) : -1;
            int is1 = s1 != null ? Array.IndexOf(bones, s1) : -1;
            int is2 = Array.IndexOf(bones, s2);
            int i1 = Array.IndexOf(bones, t1);
            int i2 = Array.IndexOf(bones, t2);
            int i3 = Array.IndexOf(bones, t3);
            int iBreast = -1;
            for (int b = 0; b < bones.Length; b++)
                if (bones[b] != null && bones[b].name.EndsWith("breast", StringComparison.Ordinal)) { iBreast = b; break; }
            if (is2 < 0) return (float[])FallbackChestProfile.Clone();

            var mS2 = bindposes[is2];
            var mS1 = is1 >= 0 ? bindposes[is1] : Matrix4x4.identity;
            var mSp = isp >= 0 ? bindposes[isp] : Matrix4x4.identity;
            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            if (verts == null || weights == null || weights.Length != verts.Length)
                return (float[])FallbackChestProfile.Clone();

            var rawMax = new float[ProfileBins];
            for (int i = 0; i < ProfileBins; i++) rawMax[i] = -999f;
            float maxS1Y = -999f, maxSpY = -999f;

            for (int v = 0; v < verts.Length; v++)
            {
                var bw = weights[v];
                if (IsTieWeight(bw, i1, i2, i3)) continue;
                int b0 = bw.boneIndex0;
                if (b0 != is2 && b0 != is1 && b0 != isp && b0 != iBreast) continue;

                var ps = mS2.MultiplyPoint3x4(verts[v]);
                if (Mathf.Abs(ps.z) < 0.035f && ps.y > 0.04f)
                {
                    int b = Mathf.FloorToInt((ps.x - ProfileXMin) / ProfileXStep);
                    if (b >= 0 && b < ProfileBins && ps.y > rawMax[b])
                        rawMax[b] = ps.y;
                }
                if (is1 >= 0 && b0 == is1)
                {
                    var p1 = mS1.MultiplyPoint3x4(verts[v]);
                    if (Mathf.Abs(p1.z) < 0.035f && p1.x > -0.06f && p1.x < 0.14f && p1.y > maxS1Y)
                        maxS1Y = p1.y;
                }
                if (isp >= 0 && b0 == isp)
                {
                    var p0 = mSp.MultiplyPoint3x4(verts[v]);
                    if (Mathf.Abs(p0.z) < 0.035f && p0.x > -0.06f && p0.x < 0.12f && p0.y > maxSpY)
                        maxSpY = p0.y;
                }
            }

            if (maxS1Y > 0.05f) spine1FrontY = maxS1Y;
            if (maxSpY > 0.05f) spineFrontY = maxSpY;

            float lastValid = 0.125f;
            bool anyValid = false;
            for (int i = 0; i < ProfileBins; i++)
            {
                if (rawMax[i] > 0f)
                {
                    lastValid = rawMax[i];
                    anyValid = true;
                }
                else
                {
                    rawMax[i] = lastValid;
                }
            }
            if (!anyValid) return (float[])FallbackChestProfile.Clone();

            return rawMax;
        }

        static bool IsTieWeight(in BoneWeight bw, int i1, int i2, int i3)
        {
            if (bw.weight0 > 0.05f && (bw.boneIndex0 == i1 || bw.boneIndex0 == i2 || bw.boneIndex0 == i3)) return true;
            if (bw.weight1 > 0.20f && (bw.boneIndex1 == i1 || bw.boneIndex1 == i2 || bw.boneIndex1 == i3)) return true;
            if (bw.weight2 > 0.20f && (bw.boneIndex2 == i1 || bw.boneIndex2 == i2 || bw.boneIndex2 == i3)) return true;
            if (bw.weight3 > 0.20f && (bw.boneIndex3 == i1 || bw.boneIndex3 == i2 || bw.boneIndex3 == i3)) return true;
            return false;
        }

        static float SampleChestY(float[] prof, float x)
        {
            float f = (x - ProfileXMin) / ProfileXStep;
            int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, prof.Length - 1);
            int i1 = Mathf.Clamp(i0 + 1, 0, prof.Length - 1);
            return Mathf.Lerp(prof[i0], prof[i1], Mathf.Clamp01(f - i0));
        }

        static bool IsTieStaticAtRest(AnimationClip clip, RigCache rig)
        {
            var c1 = BindBoneCurves(clip, rig.Tie1Path, rig.Tie1);
            var c2 = BindBoneCurves(clip, rig.Tie2Path, rig.Tie2);
            var c3 = BindBoneCurves(clip, rig.Tie3Path, rig.Tie3);
            Quaternion r1 = rig.RestQ1;
            Quaternion r2 = rig.RestQ2;
            Quaternion r3 = rig.RestQ3;

            float dur = clip.length;
            int samples = Mathf.Max(2, Mathf.CeilToInt(dur * 15f));
            for (int i = 0; i <= samples; i++)
            {
                float t = dur * i / samples;
                c1.Eval(t, out _, out var q1, out _);
                if (Quaternion.Angle(r1, q1) > StaticTieThresholdDeg) return false;
                c2.Eval(t, out _, out var q2, out _);
                if (Quaternion.Angle(r2, q2) > StaticTieThresholdDeg) return false;
                c3.Eval(t, out _, out var q3, out _);
                if (Quaternion.Angle(r3, q3) > StaticTieThresholdDeg) return false;
            }
            return true;
        }

        static BoneCurves[] BindChainCurves(AnimationClip clip, RigCache rig)
        {
            var res = new BoneCurves[rig.Spine2Chain.Length];
            for (int i = 0; i < res.Length; i++)
                res[i] = BindBoneCurves(clip, rig.Spine2ChainPaths[i], rig.Spine2Chain[i]);
            return res;
        }

        static BoneCurves BindBoneCurves(AnimationClip clip, string path, Transform tr)
        {
            AnimationCurve Get(string prop) =>
                AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop));
            return new BoneCurves
            {
                Px = Get("m_LocalPosition.x"),
                Py = Get("m_LocalPosition.y"),
                Pz = Get("m_LocalPosition.z"),
                Rx = Get("m_LocalRotation.x"),
                Ry = Get("m_LocalRotation.y"),
                Rz = Get("m_LocalRotation.z"),
                Rw = Get("m_LocalRotation.w"),
                Sx = Get("m_LocalScale.x"),
                Sy = Get("m_LocalScale.y"),
                Sz = Get("m_LocalScale.z"),
                DefPos = tr.localPosition,
                DefRot = tr.localRotation,
                DefScale = tr.localScale,
            };
        }

        static void EvalTorsoFrame(
            float t,
            RigCache rig,
            BoneCurves[] chainCurves,
            in BoneCurves tie1Curves,
            out Matrix4x4 mS2,
            out Matrix4x4 mS1,
            out Matrix4x4 mSp,
            out Vector3 tie1WorldPos)
        {
            Matrix4x4 m = Matrix4x4.identity;
            mSp = Matrix4x4.identity;
            mS1 = Matrix4x4.identity;
            for (int i = 0; i < chainCurves.Length; i++)
            {
                chainCurves[i].Eval(t, out var p, out var r, out var s);
                m *= Matrix4x4.TRS(p, r, s);
                if (i == rig.SpineIdxInChain) mSp = m;
                else if (i == rig.Spine1IdxInChain) mS1 = m;
            }
            mS2 = m;
            tie1Curves.Eval(t, out var t1Pos, out _, out _);
            tie1WorldPos = mS2.MultiplyPoint3x4(t1Pos);
        }

        static void SolveEquilibrium(
            RigCache rig,
            in Matrix4x4 mS2,
            in Matrix4x4 mS1,
            in Matrix4x4 mSp,
            Vector3 p1,
            out Vector3 p2,
            out Vector3 p3,
            out Vector3 p4)
        {
            Vector3 s2Down = ((Vector3)mS2.GetColumn(0)).normalized; // spine2 +X = down torso
            Vector3 s2Out = ((Vector3)mS2.GetColumn(1)).normalized;  // spine2 +Y = chest outward
            Vector3 dir = (Vector3.down * 0.72f + s2Down * 0.65f - s2Out * 0.18f).normalized;
            if (dir.sqrMagnitude < 1e-4f) dir = s2Down;
            p2 = p1 + dir * rig.L1;
            p3 = p2 + dir * rig.L2;
            p4 = p3 + dir * rig.L3;
            Vector3 prev2 = p2, prev3 = p3, prev4 = p4;
            for (int i = 0; i < 16; i++)
                StepVerlet(rig, mS2, mS1, mSp, p1, SimDt, ref p2, ref p3, ref p4, ref prev2, ref prev3, ref prev4);
        }

        static void StepVerlet(
            RigCache rig,
            in Matrix4x4 mS2,
            in Matrix4x4 mS1,
            in Matrix4x4 mSp,
            Vector3 p1,
            float dt,
            ref Vector3 p2,
            ref Vector3 p3,
            ref Vector3 p4,
            ref Vector3 prev2,
            ref Vector3 prev3,
            ref Vector3 prev4)
        {
            Vector3 s2Down = ((Vector3)mS2.GetColumn(0)).normalized;
            Vector3 s2Out = ((Vector3)mS2.GetColumn(1)).normalized;
            // Gravity + torso-down cohesion + gentle chest-hugging bias (keeps tie draped in runs/falls).
            Vector3 accel = Vector3.down * 9.8f + s2Down * 6.0f - s2Out * 2.4f;
            float dt2 = dt * dt;

            Vector3 n2 = p2 + (p2 - prev2) * 0.68f + accel * dt2;
            Vector3 n3 = p3 + (p3 - prev3) * 0.71f + accel * dt2;
            Vector3 n4 = p4 + (p4 - prev4) * 0.73f + accel * dt2;

            prev2 = p2; prev3 = p3; prev4 = p4;
            p2 = n2; p3 = n3; p4 = n4;

            ConstrainChain(rig, mS2, mS1, mSp, p1, ref p2, ref p3, ref p4);
        }

        static void ConstrainChain(
            RigCache rig,
            in Matrix4x4 mS2,
            in Matrix4x4 mS1,
            in Matrix4x4 mSp,
            Vector3 p1,
            ref Vector3 p2,
            ref Vector3 p3,
            ref Vector3 p4)
        {
            Matrix4x4 invS2 = mS2.inverse;
            bool hasS1 = rig.Spine1IdxInChain >= 0;
            bool hasSp = rig.SpineIdxInChain >= 0;
            Matrix4x4 invS1 = hasS1 ? mS1.inverse : Matrix4x4.identity;
            Matrix4x4 invSp = hasSp ? mSp.inverse : Matrix4x4.identity;

            for (int it = 0; it < 6; it++)
            {
                p2 = EnforceLength(p1, p2, rig.L1);
                p3 = EnforceLength(p2, p3, rig.L2);
                p4 = EnforceLength(p3, p4, rig.L3);

                p2 = ConstrainNode(rig, mS2, invS2, mS1, invS1, hasS1, mSp, invSp, hasSp, p2, 0);
                p3 = ConstrainNode(rig, mS2, invS2, mS1, invS1, hasS1, mSp, invSp, hasSp, p3, 1);
                p3 = PushClearMidpoint(rig, mS2, invS2, p2, p3);
                p4 = ConstrainNode(rig, mS2, invS2, mS1, invS1, hasS1, mSp, invSp, hasSp, p4, 2);
                p4 = PushClearMidpoint(rig, mS2, invS2, p3, p4);

                p2 = EnforceLength(p1, p2, rig.L1);
                p3 = EnforceLength(p2, p3, rig.L2);
                p4 = EnforceLength(p3, p4, rig.L3);
            }
        }

        static Vector3 EnforceLength(Vector3 parent, Vector3 child, float len)
        {
            Vector3 d = child - parent;
            float mag = d.magnitude;
            return mag > 1e-6f ? parent + d * (len / mag) : parent + Vector3.down * len;
        }

        static Vector3 ConstrainNode(
            RigCache rig,
            in Matrix4x4 mS2,
            in Matrix4x4 invS2,
            in Matrix4x4 mS1,
            in Matrix4x4 invS1,
            bool hasS1,
            in Matrix4x4 mSp,
            in Matrix4x4 invSp,
            bool hasSp,
            Vector3 worldPos,
            int nodeIdx)
        {
            Vector3 loc = invS2.MultiplyPoint3x4(worldPos);
            float maxLat = nodeIdx == 0 ? 0.022f : (nodeIdx == 1 ? 0.055f : 0.090f);
            loc.z = Mathf.Clamp(loc.z, -maxLat, maxLat);

            float minY = SampleChestY(rig.ChestProfile, loc.x) + ChestClearance;

            // Respect mid/lower torso flex when crouching or bending forward.
            if (nodeIdx >= 1 && hasS1)
            {
                Vector3 ls1 = invS1.MultiplyPoint3x4(worldPos);
                if (ls1.x > -0.05f && ls1.x < 0.22f)
                {
                    float minYs1 = rig.Spine1FrontY + ChestClearance;
                    if (ls1.y < minYs1)
                    {
                        ls1.y = minYs1;
                        Vector3 locFromS1 = invS2.MultiplyPoint3x4(mS1.MultiplyPoint3x4(ls1));
                        if (locFromS1.y > minY) minY = locFromS1.y;
                    }
                }
            }
            if (nodeIdx >= 2 && hasSp)
            {
                Vector3 lsp = invSp.MultiplyPoint3x4(worldPos);
                if (lsp.x > -0.05f && lsp.x < 0.16f)
                {
                    float minYsp = rig.SpineFrontY + ChestClearance;
                    if (lsp.y < minYsp)
                    {
                        lsp.y = minYsp;
                        Vector3 locFromSp = invS2.MultiplyPoint3x4(mSp.MultiplyPoint3x4(lsp));
                        if (locFromSp.y > minY) minY = locFromSp.y;
                    }
                }
            }

            // Cap maximum outward float off the chest so forward leans/falls stay grounded.
            float maxOutY = minY + (nodeIdx == 0 ? 0.018f : (nodeIdx == 1 ? 0.044f : 0.080f));
            if (loc.y < minY) loc.y = minY;
            else if (loc.y > maxOutY) loc.y = maxOutY;

            // Never fold upward above the collar.
            float minX = nodeIdx == 0 ? -0.10f : (nodeIdx == 1 ? 0.02f : 0.12f);
            if (loc.x < minX) loc.x = minX;

            Vector3 res = mS2.MultiplyPoint3x4(loc);
            // Floor clearance in root space so downed/death poses never poke through ground.
            if (res.y < 0.03f) res.y = 0.03f;
            return res;
        }

        static Vector3 PushClearMidpoint(RigCache rig, in Matrix4x4 mS2, in Matrix4x4 invS2, Vector3 parentWorld, Vector3 childWorld)
        {
            Vector3 midLoc = invS2.MultiplyPoint3x4((parentWorld + childWorld) * 0.5f);
            float minMidY = SampleChestY(rig.ChestProfile, midLoc.x) + ChestClearance;
            if (midLoc.y >= minMidY) return childWorld;
            Vector3 childLoc = invS2.MultiplyPoint3x4(childWorld);
            childLoc.y += (minMidY - midLoc.y);
            return mS2.MultiplyPoint3x4(childLoc);
        }

        static void ExtractLocalRotations(
            in Matrix4x4 mS2,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Vector3 p4,
            out Quaternion q1Local,
            out Quaternion q2Local,
            out Quaternion q3Local)
        {
            Quaternion s2Rot = mS2.rotation;
            Vector3 chestIn = -((Vector3)mS2.GetColumn(1)).normalized;

            Vector3 d1 = (p2 - p1).normalized;
            Vector3 d2 = (p3 - p2).normalized;
            Vector3 d3 = (p4 - p3).normalized;

            // Bone axis along tie is local -Z (so +Z = -dir); back-of-tie normal is local +Y (chestIn).
            Quaternion w1 = SafeLook(-d1, chestIn, s2Rot);
            Quaternion w2 = SafeLook(-d2, chestIn, w1);
            Quaternion w3 = SafeLook(-d3, chestIn, w2);

            q1Local = Quaternion.Normalize(Quaternion.Inverse(s2Rot) * w1);
            q2Local = Quaternion.Normalize(Quaternion.Inverse(w1) * w2);
            q3Local = Quaternion.Normalize(Quaternion.Inverse(w2) * w3);
        }

        static Quaternion SafeLook(Vector3 forward, Vector3 up, Quaternion fallback)
        {
            if (forward.sqrMagnitude < 1e-6f) return fallback;
            Vector3 perpUp = up - forward * Vector3.Dot(up, forward);
            if (perpUp.sqrMagnitude < 1e-5f)
                perpUp = Vector3.Cross(forward, Vector3.right);
            if (perpUp.sqrMagnitude < 1e-5f)
                perpUp = Vector3.Cross(forward, Vector3.up);
            return Quaternion.LookRotation(forward, perpUp.normalized);
        }

        static void CloseLoopSeam(float[] times, Quaternion[] rots, float dur)
        {
            int n = rots.Length;
            Quaternion q0 = rots[0];
            Quaternion qEnd = rots[n - 1];
            Quaternion qTarget = Quaternion.Dot(q0, qEnd) < 0f
                ? new Quaternion(-q0.x, -q0.y, -q0.z, -q0.w)
                : q0;
            Quaternion qErr = qTarget * Quaternion.Inverse(qEnd);
            float blendDur = Mathf.Min(dur * 0.18f, 0.14f);
            float blendStart = dur - blendDur;
            for (int i = 0; i < n; i++)
            {
                if (times[i] < blendStart) continue;
                float u = Mathf.Clamp01((times[i] - blendStart) / Mathf.Max(1e-4f, blendDur));
                float s = u * u * (3f - 2f * u);
                rots[i] = Quaternion.Normalize(Quaternion.Slerp(Quaternion.identity, qErr, s) * rots[i]);
            }
            rots[n - 1] = qTarget;
        }

        static void WriteRotationCurves(AnimationClip clip, string path, float[] times, Quaternion[] rots, bool loop)
        {
            int n = times.Length;
            var kx = new Keyframe[n];
            var ky = new Keyframe[n];
            var kz = new Keyframe[n];
            var kw = new Keyframe[n];

            Quaternion prev = Quaternion.identity;
            for (int i = 0; i < n; i++)
            {
                Quaternion q = Quaternion.Normalize(rots[i]);
                if (i > 0 && Quaternion.Dot(prev, q) < 0f)
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                prev = q;
                float t = times[i];
                kx[i] = new Keyframe(t, q.x);
                ky[i] = new Keyframe(t, q.y);
                kz[i] = new Keyframe(t, q.z);
                kw[i] = new Keyframe(t, q.w);
            }

            ApplyTangents(kx, loop);
            ApplyTangents(ky, loop);
            ApplyTangents(kz, loop);
            ApplyTangents(kw, loop);

            var bindings = new[]
            {
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"),
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"),
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"),
                EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"),
            };
            var curves = new[]
            {
                new AnimationCurve(kx),
                new AnimationCurve(ky),
                new AnimationCurve(kz),
                new AnimationCurve(kw),
            };
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
        }

        static void ApplyTangents(Keyframe[] keys, bool loop)
        {
            int n = keys.Length;
            if (n < 2) return;
            if (n == 2)
            {
                float dt = keys[1].time - keys[0].time;
                float s = dt > 1e-6f ? (keys[1].value - keys[0].value) / dt : 0f;
                keys[0].inTangent = keys[0].outTangent = s;
                keys[1].inTangent = keys[1].outTangent = s;
                keys[0].weightedMode = keys[1].weightedMode = WeightedMode.None;
                return;
            }

            var h = new float[n - 1];
            var d = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                h[i] = keys[i + 1].time - keys[i].time;
                d[i] = h[i] > 1e-6f ? (keys[i + 1].value - keys[i].value) / h[i] : 0f;
            }

            for (int i = 1; i < n - 1; i++)
            {
                float slope = (d[i - 1] * d[i] <= 0f)
                    ? 0f
                    : (2f * h[i] + h[i - 1] + h[i] + 2f * h[i - 1])
                      / ((2f * h[i] + h[i - 1]) / d[i - 1] + (h[i] + 2f * h[i - 1]) / d[i]);
                keys[i].inTangent = keys[i].outTangent = slope;
                keys[i].weightedMode = WeightedMode.None;
            }

            if (loop)
            {
                float sign = Mathf.Abs(keys[0].value) > 0.05f
                    && Mathf.Abs(keys[n - 1].value + keys[0].value) < Mathf.Abs(keys[n - 1].value - keys[0].value)
                    ? -1f : 1f;
                float dEndAligned = d[n - 2] * sign;
                float seamSlope = (dEndAligned * d[0] <= 0f)
                    ? 0f
                    : (2f * h[0] + h[n - 2] + h[0] + 2f * h[n - 2])
                      / ((2f * h[0] + h[n - 2]) / dEndAligned + (h[0] + 2f * h[n - 2]) / d[0]);
                keys[0].inTangent = keys[0].outTangent = seamSlope;
                keys[0].weightedMode = WeightedMode.None;
                keys[n - 1].inTangent = keys[n - 1].outTangent = seamSlope * sign;
                keys[n - 1].weightedMode = WeightedMode.None;
            }
            else
            {
                keys[0].inTangent = keys[0].outTangent = d[0];
                keys[0].weightedMode = WeightedMode.None;
                keys[n - 1].inTangent = keys[n - 1].outTangent = d[n - 2];
                keys[n - 1].weightedMode = WeightedMode.None;
            }
        }
    }
}
