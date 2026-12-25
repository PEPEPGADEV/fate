using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Deterministic forearm-capsule collision solver for Fate/Samurai Remnant Okada Izo
    /// (<c>okada.fbx</c>) kimono sleeve chains (<c>sodea..sodeh_l/r_000_osg_root..003_osg</c>).
    /// Exported OSG cloth animation clips droop under gravity without arm capsule colliders,
    /// pulling upper/front sleeve walls straight through the black inner forearm (<c>sforearm_*</c>)
    /// in idle, showcase (<c>snt_s03</c>), walk, and attack animations.
    /// Pushing penetrating sleeve segments smoothly outside the measured forearm cross-section on
    /// their bind-pose side at import time fixes gameplay, <c>LobbyStagePreview</c>,
    /// <c>MatchPodiumStage</c>, and Editor previews with zero runtime cost while preserving the
    /// natural gravity drape of the hanging kimono sleeve pouch (<c>soded/e/f</c>).
    /// </summary>
    internal static class OkadaSleeveCollider
    {
        const int ProfileBins = 8;
        const float BinStep = 0.045f; // covers forearm -X in [0 .. 0.36 m] (elbow=0, wrist=-0.33)
        const float ClothClearance = 0.016f; // covers sleeve thickness + chord sag between adjacent sode strips
        const float DefaultTipLen = 0.068f; // cuff edge vertices extend ~0.058..0.065 m past sode*_003_osg along -X
        const float ActiveXMin = -0.36f;
        const float ActiveXMax = 0.02f;
        const string ChainLetters = "abcdefgh";

        sealed class SleeveChain
        {
            public readonly Transform[] Bones = new Transform[4];
            public readonly string[] Paths = new string[4];
            public Vector2 BindOutwardDir;
            public readonly float[] BindRadii = new float[5];
            public float TipLength;
        }

        sealed class ArmSide
        {
            public string Side; // "l" or "r"
            public Transform Forearm;
            public readonly float[] CenterY = new float[ProfileBins];
            public readonly float[] CenterZ = new float[ProfileBins];
            public readonly float[] Radius = new float[ProfileBins];
            public readonly List<SleeveChain> Chains = new List<SleeveChain>(8);
        }

        sealed class RigCache
        {
            public int RootId;
            public ArmSide Left;
            public ArmSide Right;
        }

        static RigCache cachedRig;

        public static bool ConstrainClip(GameObject root, AnimationClip clip)
        {
            if (root == null || clip == null) return false;
            var rig = ResolveRig(root);
            if (rig == null) return false;

            float dur = clip.length;
            float fps = clip.frameRate > 1f ? clip.frameRate : 30f;
            bool loop = clip.isLooping || clip.wrapMode == WrapMode.Loop;
            int outKeys = Mathf.Max(2, Mathf.RoundToInt(dur * fps) + 1);
            var outTimes = new float[outKeys];
            for (int i = 0; i < outKeys; i++)
                outTimes[i] = i == outKeys - 1 ? dur : Mathf.Min(dur, i / fps);

            bool anyModified = false;
            anyModified |= ConstrainArmSide(clip, rig.Left, outTimes, dur, loop);
            anyModified |= ConstrainArmSide(clip, rig.Right, outTimes, dur, loop);
            return anyModified;
        }

        /// <summary>
        /// Constrains the prefab's default un-animated sleeve rotations so Inspector/Scene previews
        /// and rest-pose AO baking (<see cref="HeroMeshAoBaker"/>) also sit cleanly outside the arm.
        /// </summary>
        public static bool ApplyDefaultRestPose(GameObject root)
        {
            if (root == null) return false;
            var rig = ResolveRig(root);
            if (rig == null) return false;

            bool changed = false;
            changed |= ConstrainArmRestPose(rig.Left);
            changed |= ConstrainArmRestPose(rig.Right);
            cachedRig = null;
            return changed;
        }

        static bool ConstrainArmSide(
            AnimationClip clip,
            ArmSide side,
            float[] outTimes,
            float dur,
            bool loop)
        {
            if (side == null || side.Chains.Count == 0) return false;

            int outKeys = outTimes.Length;
            var curves = new HeroAnimCurveUtils.BoneCurves[4];
            var qOut0 = new Quaternion[outKeys];
            var qOut1 = new Quaternion[outKeys];
            var qOut2 = new Quaternion[outKeys];
            var qOut3 = new Quaternion[outKeys];
            var pos = new Vector3[5];
            var rot = new Quaternion[4];
            var len = new float[4];

            bool sideModified = false;
            for (int ci = 0; ci < side.Chains.Count; ci++)
            {
                var chain = side.Chains[ci];
                for (int j = 0; j < 4; j++)
                    curves[j] = HeroAnimCurveUtils.BindBoneCurves(clip, chain.Paths[j], chain.Bones[j]);

                bool chainModified = false;
                for (int k = 0; k < outKeys; k++)
                {
                    float t = outTimes[k];
                    // Evaluate chain in forearm-local space (b0 is a direct child of forearm).
                    curves[0].Eval(t, out Vector3 p0, out Quaternion q0, out Vector3 s0);
                    pos[0] = p0;
                    rot[0] = q0;
                    Vector3 curScale = s0;
                    for (int j = 1; j < 4; j++)
                    {
                        curves[j].Eval(t, out Vector3 pj, out Quaternion qj, out Vector3 sj);
                        pos[j] = pos[j - 1] + rot[j - 1] * Vector3.Scale(curScale, pj);
                        rot[j] = Quaternion.Normalize(rot[j - 1] * qj);
                        len[j - 1] = (pos[j] - pos[j - 1]).magnitude;
                        curScale = Vector3.Scale(curScale, sj);
                    }
                    len[3] = chain.TipLength;
                    pos[4] = pos[3] + rot[3] * new Vector3(-len[3], 0f, 0f);

                    if (SolveChainCollision(side, chain, pos, rot, len))
                        chainModified = true;

                    qOut0[k] = rot[0];
                    qOut1[k] = Quaternion.Normalize(Quaternion.Inverse(rot[0]) * rot[1]);
                    qOut2[k] = Quaternion.Normalize(Quaternion.Inverse(rot[1]) * rot[2]);
                    qOut3[k] = Quaternion.Normalize(Quaternion.Inverse(rot[2]) * rot[3]);
                }

                if (!chainModified) continue;
                sideModified = true;

                if (loop && outKeys >= 3)
                {
                    HeroAnimCurveUtils.CloseLoopSeam(outTimes, qOut0, dur);
                    HeroAnimCurveUtils.CloseLoopSeam(outTimes, qOut1, dur);
                    HeroAnimCurveUtils.CloseLoopSeam(outTimes, qOut2, dur);
                    HeroAnimCurveUtils.CloseLoopSeam(outTimes, qOut3, dur);
                }

                HeroAnimCurveUtils.WriteRotationCurves(clip, chain.Paths[0], outTimes, qOut0, loop);
                HeroAnimCurveUtils.WriteRotationCurves(clip, chain.Paths[1], outTimes, qOut1, loop);
                HeroAnimCurveUtils.WriteRotationCurves(clip, chain.Paths[2], outTimes, qOut2, loop);
                HeroAnimCurveUtils.WriteRotationCurves(clip, chain.Paths[3], outTimes, qOut3, loop);
            }
            return sideModified;
        }

        static bool ConstrainArmRestPose(ArmSide side)
        {
            if (side == null || side.Forearm == null) return false;
            var pos = new Vector3[5];
            var rot = new Quaternion[4];
            var len = new float[4];
            bool changed = false;

            for (int ci = 0; ci < side.Chains.Count; ci++)
            {
                var chain = side.Chains[ci];
                pos[0] = chain.Bones[0].localPosition;
                rot[0] = chain.Bones[0].localRotation;
                Vector3 curScale = chain.Bones[0].localScale;
                for (int j = 1; j < 4; j++)
                {
                    pos[j] = pos[j - 1] + rot[j - 1] * Vector3.Scale(curScale, chain.Bones[j].localPosition);
                    rot[j] = Quaternion.Normalize(rot[j - 1] * chain.Bones[j].localRotation);
                    len[j - 1] = (pos[j] - pos[j - 1]).magnitude;
                    curScale = Vector3.Scale(curScale, chain.Bones[j].localScale);
                }
                len[3] = chain.TipLength;
                pos[4] = pos[3] + rot[3] * new Vector3(-len[3], 0f, 0f);

                if (!SolveChainCollision(side, chain, pos, rot, len)) continue;
                changed = true;
                chain.Bones[0].localRotation = rot[0];
                for (int j = 1; j < 4; j++)
                    chain.Bones[j].localRotation = Quaternion.Normalize(Quaternion.Inverse(rot[j - 1]) * rot[j]);
            }
            return changed;
        }

        static bool SolveChainCollision(
            ArmSide side,
            SleeveChain chain,
            Vector3[] pos,
            Quaternion[] rot,
            float[] len)
        {
            bool moved = false;
            Vector2 bDir = chain.BindOutwardDir;
            Vector2 bPerp = new Vector2(-bDir.y, bDir.x);

            for (int j = 0; j < 4; j++)
            {
                float segLen = len[j];
                if (segLen < 1e-5f) continue;

                Vector3 pStart = pos[j];
                Vector3 pEnd = pos[j + 1];
                if (pEnd.x > ActiveXMax || pEnd.x < ActiveXMin) continue;

                SampleForearmProfile(side, pEnd.x, out float cY, out float cZ, out float rArm);
                float minR = Mathf.Max(rArm + ClothClearance, Mathf.Min(chain.BindRadii[j + 1], rArm + ClothClearance + 0.004f));

                Vector2 v = new Vector2(pEnd.y - cY, pEnd.z - cZ);
                float dist = v.magnitude;
                float u = Vector2.Dot(v, bDir);
                float w = Vector2.Dot(v, bPerp);

                // Trigger if inside the capsule OR if the bone has crossed past the forearm axis
                // to the opposite side of its bind-pose wall (even on violent attack whips that
                // overshoot past the far side and would otherwise slice through the arm mid-frame).
                bool crossed = u < minR * 0.25f;
                if (dist >= minR && !crossed) continue;

                // Continuous, smooth pushout direction on the bind-pose side of the forearm:
                // clamps tangential slide smoothly to <= ~66 deg from bindDir so the sleeve never
                // inverts through the arm while still allowing natural drape/sway along the surface.
                float uFloor = minR * 0.40f;
                float wLimit = minR * 0.9165f; // sqrt(1 - 0.40^2)
                float targetU = Mathf.Max(u, uFloor);
                float targetW = Mathf.Clamp(w, -wLimit, wLimit);
                Vector2 pushDir = (bDir * targetU + bPerp * targetW).normalized;

                Vector2 targetYZ = new Vector2(cY, cZ) + pushDir * minR;
                float dy = targetYZ.x - pStart.y;
                float dz = targetYZ.y - pStart.z;
                float remSq = segLen * segLen - dy * dy - dz * dz;
                Vector3 newEnd;
                if (remSq > 1e-6f)
                {
                    newEnd = new Vector3(pStart.x - Mathf.Sqrt(remSq), targetYZ.x, targetYZ.y);
                }
                else
                {
                    Vector3 aim = new Vector3(pEnd.x - pStart.x, dy, dz);
                    if (aim.sqrMagnitude < 1e-8f)
                        aim = new Vector3(-1f, pushDir.x, pushDir.y);
                    newEnd = pStart + aim.normalized * segLen;
                }

                Vector3 oldDir = (pEnd - pStart).normalized;
                Vector3 newDir = (newEnd - pStart).normalized;
                Quaternion swing = Quaternion.FromToRotation(oldDir, newDir);
                if (Quaternion.Angle(Quaternion.identity, swing) < 0.05f) continue;

                moved = true;
                rot[j] = Quaternion.Normalize(swing * rot[j]);
                for (int k = j + 1; k <= 4; k++)
                    pos[k] = pStart + swing * (pos[k] - pStart);
                for (int k = j + 1; k < 4; k++)
                    rot[k] = Quaternion.Normalize(swing * rot[k]);
            }

            return moved;
        }

        static void SampleForearmProfile(ArmSide side, float x, out float cY, out float cZ, out float rad)
        {
            float fBin = Mathf.Clamp(-x / BinStep - 0.5f, 0f, ProfileBins - 1.001f);
            int bLo = Mathf.FloorToInt(fBin);
            int bHi = Mathf.Min(ProfileBins - 1, bLo + 1);
            float frac = fBin - bLo;
            cY = Mathf.Lerp(side.CenterY[bLo], side.CenterY[bHi], frac);
            cZ = Mathf.Lerp(side.CenterZ[bLo], side.CenterZ[bHi], frac);
            rad = Mathf.Lerp(side.Radius[bLo], side.Radius[bHi], frac);
        }

        static RigCache ResolveRig(GameObject root)
        {
            int rootId = root.GetInstanceID();
            if (cachedRig != null && cachedRig.RootId == rootId
                && cachedRig.Left != null && cachedRig.Left.Forearm != null)
                return cachedRig;

            var tfMap = new Dictionary<string, Transform>(320, StringComparer.Ordinal);
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                if (!tfMap.ContainsKey(tr.name)) tfMap[tr.name] = tr;

            if (!tfMap.TryGetValue("forearm_l", out var faL) || !tfMap.TryGetValue("forearm_r", out var faR))
                return null;

            SkinnedMeshRenderer bodySmr = FindBodySmr(root);
            Mesh mesh = bodySmr != null ? bodySmr.sharedMesh : null;
            Transform[] smrBones = bodySmr != null ? bodySmr.bones : null;
            Matrix4x4[] bindposes = mesh != null ? mesh.bindposes : null;
            Dictionary<string, int> boneIdx = null;
            if (mesh != null && mesh.isReadable && smrBones != null && bindposes != null && bindposes.Length == smrBones.Length)
            {
                boneIdx = new Dictionary<string, int>(smrBones.Length, StringComparer.Ordinal);
                for (int i = 0; i < smrBones.Length; i++)
                    if (smrBones[i] != null && !boneIdx.ContainsKey(smrBones[i].name))
                        boneIdx[smrBones[i].name] = i;
            }

            var left = BuildArmSide(root, "l", faL, tfMap, mesh, smrBones, bindposes, boneIdx);
            var right = BuildArmSide(root, "r", faR, tfMap, mesh, smrBones, bindposes, boneIdx);
            if (left.Chains.Count == 0 && right.Chains.Count == 0)
                return null;

            cachedRig = new RigCache { RootId = rootId, Left = left, Right = right };
            return cachedRig;
        }

        static ArmSide BuildArmSide(
            GameObject root,
            string side,
            Transform forearm,
            Dictionary<string, Transform> tfMap,
            Mesh mesh,
            Transform[] smrBones,
            Matrix4x4[] bindposes,
            Dictionary<string, int> boneIdx)
        {
            var arm = new ArmSide { Side = side, Forearm = forearm };
            BuildForearmProfile(arm, mesh, smrBones, bindposes, boneIdx);

            // Measure per-chain cuff tip extent along sode*_003_osg -X from Sub[3] sleeve vertices.
            var tipExtents = MeasureSleeveTipExtents(side, mesh, smrBones, bindposes);

            int faBi = -1;
            bool hasBind = boneIdx != null && boneIdx.TryGetValue("forearm_" + side, out faBi);
            Matrix4x4 invFa = hasBind ? bindposes[faBi] : Matrix4x4.identity;

            for (int c = 0; c < ChainLetters.Length; c++)
            {
                char ch = ChainLetters[c];
                string n0 = $"sode{ch}_{side}_000_osg_root";
                string n1 = $"sode{ch}_{side}_001_osg";
                string n2 = $"sode{ch}_{side}_002_osg";
                string n3 = $"sode{ch}_{side}_003_osg";
                if (!tfMap.TryGetValue(n0, out var b0) || !tfMap.TryGetValue(n1, out var b1)
                    || !tfMap.TryGetValue(n2, out var b2) || !tfMap.TryGetValue(n3, out var b3))
                    continue;
                if (b0.parent != forearm) continue;

                var chain = new SleeveChain
                {
                    TipLength = tipExtents.TryGetValue(n3, out float measuredTip)
                        ? Mathf.Clamp(measuredTip + 0.004f, 0.055f, 0.085f)
                        : DefaultTipLen,
                };
                chain.Bones[0] = b0; chain.Bones[1] = b1; chain.Bones[2] = b2; chain.Bones[3] = b3;
                for (int j = 0; j < 4; j++)
                    chain.Paths[j] = AnimationUtility.CalculateTransformPath(chain.Bones[j], root.transform);

                Vector2 dirSum = Vector2.zero;
                for (int j = 0; j < 4; j++)
                {
                    Vector3 lp = hasBind && boneIdx.TryGetValue(chain.Bones[j].name, out int bi)
                        ? invFa.MultiplyPoint3x4(bindposes[bi].inverse.MultiplyPoint3x4(Vector3.zero))
                        : forearm.InverseTransformPoint(chain.Bones[j].position);
                    SampleForearmProfile(arm, lp.x, out float cY, out float cZ, out _);
                    Vector2 d = new Vector2(lp.y - cY, lp.z - cZ);
                    chain.BindRadii[j] = d.magnitude;
                    if (d.sqrMagnitude > 1e-8f) dirSum += d.normalized;
                }
                {
                    Vector3 lp4 = hasBind && boneIdx.TryGetValue(n3, out int bi3)
                        ? invFa.MultiplyPoint3x4(bindposes[bi3].inverse.MultiplyPoint3x4(new Vector3(-chain.TipLength, 0f, 0f)))
                        : forearm.InverseTransformPoint(b3.TransformPoint(new Vector3(-chain.TipLength, 0f, 0f)));
                    SampleForearmProfile(arm, lp4.x, out float cY, out float cZ, out _);
                    chain.BindRadii[4] = new Vector2(lp4.y - cY, lp4.z - cZ).magnitude;
                }
                chain.BindOutwardDir = dirSum.sqrMagnitude > 1e-6f ? dirSum.normalized : Vector2.down;
                arm.Chains.Add(chain);
            }

            return arm;
        }

        static void BuildForearmProfile(
            ArmSide arm,
            Mesh mesh,
            Transform[] smrBones,
            Matrix4x4[] bindposes,
            Dictionary<string, int> boneIdx)
        {
            // Fallback measured Okada forearm profile in case mesh isn't readable.
            float ySign = arm.Side == "l" ? 1f : -1f;
            float[] fbRad = { 0.044f, 0.044f, 0.044f, 0.039f, 0.034f, 0.032f, 0.033f, 0.038f };
            for (int b = 0; b < ProfileBins; b++)
            {
                arm.CenterY[b] = 0.003f * ySign;
                arm.CenterZ[b] = 0.008f;
                arm.Radius[b] = fbRad[b];
            }

            if (mesh == null || boneIdx == null || !boneIdx.TryGetValue("forearm_" + arm.Side, out int faBi))
                return;

            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            if (verts == null || weights == null || weights.Length != verts.Length || mesh.subMeshCount == 0)
                return;

            Matrix4x4 invFa = bindposes[faBi];
            string sforePrefix = "sforearm_" + arm.Side;
            string elbowName = "elbow_" + arm.Side + "_a_ex_wj";
            string wristName = "wrist_" + arm.Side;

            var minY = new float[ProfileBins];
            var maxY = new float[ProfileBins];
            var minZ = new float[ProfileBins];
            var maxZ = new float[ProfileBins];
            var cnt = new int[ProfileBins];
            for (int b = 0; b < ProfileBins; b++)
            {
                minY[b] = 9f; maxY[b] = -9f; minZ[b] = 9f; maxZ[b] = -9f;
            }

            var seen = new HashSet<int>(mesh.GetTriangles(0));
            foreach (int vi in seen)
            {
                int bi = weights[vi].boneIndex0;
                if (bi < 0 || bi >= smrBones.Length || smrBones[bi] == null) continue;
                string bn = smrBones[bi].name;
                if (!bn.StartsWith(sforePrefix, StringComparison.Ordinal)
                    && !string.Equals(bn, elbowName, StringComparison.Ordinal)
                    && !string.Equals(bn, wristName, StringComparison.Ordinal))
                    continue;

                Vector3 lp = invFa.MultiplyPoint3x4(verts[vi]);
                int b = Mathf.Clamp(Mathf.FloorToInt(-lp.x / BinStep), 0, ProfileBins - 1);
                cnt[b]++;
                if (lp.y < minY[b]) minY[b] = lp.y;
                if (lp.y > maxY[b]) maxY[b] = lp.y;
                if (lp.z < minZ[b]) minZ[b] = lp.z;
                if (lp.z > maxZ[b]) maxZ[b] = lp.z;
            }

            for (int b = 0; b < ProfileBins; b++)
            {
                if (cnt[b] >= 6)
                {
                    arm.CenterY[b] = 0.5f * (minY[b] + maxY[b]);
                    arm.CenterZ[b] = 0.5f * (minZ[b] + maxZ[b]);
                    float ry = 0.5f * (maxY[b] - minY[b]);
                    float rz = 0.5f * (maxZ[b] - minZ[b]);
                    arm.Radius[b] = Mathf.Max(ry, rz);
                }
                else if (b > 0)
                {
                    arm.CenterY[b] = arm.CenterY[b - 1];
                    arm.CenterZ[b] = arm.CenterZ[b - 1];
                    arm.Radius[b] = arm.Radius[b - 1];
                }
            }
            if (cnt[0] < 10 && ProfileBins > 1)
            {
                arm.CenterY[0] = arm.CenterY[1];
                arm.CenterZ[0] = arm.CenterZ[1];
                arm.Radius[0] = arm.Radius[1];
            }
            // Clamp hand/glove bin so hand geometry beyond the wrist doesn't flare the sleeve cuff.
            arm.Radius[ProfileBins - 1] = Mathf.Min(arm.Radius[ProfileBins - 1], arm.Radius[ProfileBins - 2] + 0.005f);
        }

        static Dictionary<string, float> MeasureSleeveTipExtents(
            string side,
            Mesh mesh,
            Transform[] smrBones,
            Matrix4x4[] bindposes)
        {
            var res = new Dictionary<string, float>(8, StringComparer.Ordinal);
            if (mesh == null || smrBones == null || bindposes == null || mesh.subMeshCount <= 3)
                return res;

            var verts = mesh.vertices;
            var weights = mesh.boneWeights;
            string sideTag = "_" + side + "_003_osg";
            var seen = new HashSet<int>(mesh.GetTriangles(3));
            foreach (int vi in seen)
            {
                int bi = weights[vi].boneIndex0;
                if (bi < 0 || bi >= smrBones.Length || smrBones[bi] == null) continue;
                string bn = smrBones[bi].name;
                if (!bn.StartsWith("sode", StringComparison.Ordinal) || !bn.EndsWith(sideTag, StringComparison.Ordinal))
                    continue;
                float ext = -bindposes[bi].MultiplyPoint3x4(verts[vi]).x;
                if (!res.TryGetValue(bn, out float cur) || ext > cur)
                    res[bn] = ext;
            }
            return res;
        }

        static SkinnedMeshRenderer FindBodySmr(GameObject root)
        {
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer best = null;
            int bestVerts = 0;
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                int vc = smr.sharedMesh.vertexCount;
                if (vc > bestVerts)
                {
                    bestVerts = vc;
                    best = smr;
                }
            }
            return best;
        }
    }
}
