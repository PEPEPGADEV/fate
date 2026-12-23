using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float Billy3pKnifePoseBlendTime = 0.10f;
        const float Billy3pKnifeLightSwingDur = 0.34f;
        const float Billy3pKnifeHeavySwingDur = 0.52f;
        const int Billy3pKnifeStyleCount = 7;
        const int MaxBilly3pSlashes = 12;

        static readonly Color Billy3pLightRibbonColor = new Color(0.86f, 0.95f, 1.00f, 0.80f);
        static readonly Color Billy3pHeavyRibbonColor = new Color(1.00f, 0.36f, 0.16f, 0.92f);

        // Proper det=+1 reverse-icepick rotation for Karambit & Talon:
        // Ry(+90) maps CS2 (+Y ring, -Y blade base, -X claw) -> (+Y ring, -Y blade base, +Z claw),
        // then Rx(-20) tucks ring over index knuckle and sweeps the claw cleanly down-forward.
        static readonly Quaternion Billy3pCurvedGripRot =
            Quaternion.AngleAxis(-20f, Vector3.right) * Quaternion.AngleAxis(90f, Vector3.up);

        readonly struct KnifeSlashArc
        {
            public readonly Vector3 UpA, UpM, UpB, FoA, FoM, FoB, BlA, BlM, BlB, Edge;
            public KnifeSlashArc(
                Vector3 upA, Vector3 upM, Vector3 upB, Vector3 foA, Vector3 foM, Vector3 foB,
                Vector3 blA, Vector3 blM, Vector3 blB, Vector3 edge)
            {
                UpA = upA.normalized; UpM = upM.normalized; UpB = upB.normalized;
                FoA = foA.normalized; FoM = foM.normalized; FoB = foB.normalized;
                BlA = blA.normalized; BlM = blM.normalized; BlB = blB.normalized;
                Edge = edge.normalized;
            }
        }

        // Pre-normalized root-space arcs for Light Slash (elbows stay naturally bent ~40-65 deg).
        static readonly KnifeSlashArc B3pForehandArc = new KnifeSlashArc(
            new Vector3(0.58f, -0.56f, 0.59f), new Vector3(0.24f, -0.52f, 0.82f), new Vector3(-0.24f, -0.68f, 0.69f),
            new Vector3(0.52f, 0.18f, 0.83f),  new Vector3(-0.28f, -0.06f, 0.96f), new Vector3(-0.82f, -0.24f, 0.52f),
            new Vector3(0.74f, 0.22f, 0.64f),  new Vector3(-0.36f, -0.02f, 0.93f), new Vector3(-0.90f, -0.18f, 0.40f),
            new Vector3(0.34f, 0.92f, -0.18f));

        static readonly KnifeSlashArc B3pBackhandArc = new KnifeSlashArc(
            new Vector3(-0.16f, -0.68f, 0.72f), new Vector3(0.26f, -0.50f, 0.83f), new Vector3(0.64f, -0.52f, 0.57f),
            new Vector3(-0.78f, -0.18f, 0.60f), new Vector3(0.24f, -0.04f, 0.97f), new Vector3(0.80f, 0.12f, 0.59f),
            new Vector3(-0.86f, -0.10f, 0.50f), new Vector3(0.32f, 0.04f, 0.95f),  new Vector3(0.88f, 0.18f, 0.44f),
            new Vector3(-0.34f, 0.92f, -0.18f));

        static readonly Vector3 B3pSlashUpLA = new Vector3(-0.24f, -0.78f, 0.58f).normalized, B3pSlashUpLB = new Vector3(-0.42f, -0.76f, -0.49f).normalized;
        static readonly Vector3 B3pSlashFoLA = new Vector3(0.22f, -0.12f, 0.97f).normalized, B3pSlashFoLB = new Vector3(-0.26f, -0.26f, 0.93f).normalized;

        // Heavy Stab (coiled rib pullback -> explosive forward thrust) & off-hand Shadow Daggers guard.
        static readonly Vector3 B3pStabUpWind = new Vector3(0.38f, -0.66f, -0.65f).normalized, B3pStabFoWind = new Vector3(0.04f, 0.10f, 0.994f).normalized;
        static readonly Vector3 B3pStabBlWind = new Vector3(-0.04f, 0.04f, 0.998f).normalized, B3pStabEdWind = new Vector3(0.32f, 0.94f, 0.08f).normalized;
        static readonly Vector3 B3pStabUpHit = new Vector3(0.14f, -0.34f, 0.93f).normalized, B3pStabFoHit = new Vector3(-0.08f, -0.14f, 0.987f).normalized;
        static readonly Vector3 B3pStabBlHit = new Vector3(-0.10f, -0.14f, 0.985f).normalized, B3pStabEdHit = new Vector3(0.56f, 0.82f, 0.12f).normalized;
        static readonly Vector3 B3pStabUpLWind = new Vector3(-0.24f, -0.66f, 0.71f).normalized, B3pStabFoLWind = new Vector3(0.26f, -0.04f, 0.96f).normalized;
        static readonly Vector3 B3pStabUpLHit = new Vector3(-0.42f, -0.66f, -0.62f).normalized, B3pStabFoLHit = new Vector3(-0.28f, -0.24f, 0.93f).normalized;
        static readonly Vector3 B3pDualGuardUpR = new Vector3(0.22f, -0.82f, 0.53f).normalized, B3pDualGuardFoR = new Vector3(-0.34f, -0.06f, 0.94f).normalized;

        static readonly Mesh[] billy3pKnifeMeshes = new Mesh[Billy3pKnifeStyleCount];
        static readonly bool[] billy3pKnifeMeshAttempted = new bool[Billy3pKnifeStyleCount];
        static readonly Vector3[] billy3pBladeBase = new Vector3[Billy3pKnifeStyleCount];
        static readonly Vector3[] billy3pBladeTip = new Vector3[Billy3pKnifeStyleCount];
        static Mesh billy3pFallbackKnifeMesh;
        static readonly Dictionary<(FirstPersonKnifeStyle, FirstPersonKnifeSkin), Material> billy3pKnifeMaterials =
            new Dictionary<(FirstPersonKnifeStyle, FirstPersonKnifeSkin), Material>();
        static Material billy3pSlashMat;
        static bool billy3pRibbonPrecached, billy3pReloadHooked;

        static void HookBilly3pKnifeReload()
        {
            if (billy3pReloadHooked) return;
            billy3pReloadHooked = true;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeBilly3pKnifeSharedAssets;
#endif
        }

        static void DisposeBilly3pKnifeSharedAssets()
        {
            for (int i = 0; i < billy3pKnifeMeshes.Length; i++)
            {
                ViewRuntimeUtils.DestroySafe(ref billy3pKnifeMeshes[i]);
                billy3pKnifeMeshAttempted[i] = false;
            }
            ViewRuntimeUtils.DestroySafe(ref billy3pFallbackKnifeMesh);
            foreach (var mat in billy3pKnifeMaterials.Values)
                ViewRuntimeUtils.DestroySafe(mat);
            billy3pKnifeMaterials.Clear();
            ViewRuntimeUtils.DestroySafe(ref billy3pSlashMat);
        }

        struct Billy3pSlashFx
        {
            public int UnitId;
            public Vector3 OriginWorld, FacingWorld;
            public float Elapsed, Delay, Duration;
            public bool Heavy, Alt;
        }

        readonly List<Billy3pSlashFx> billy3pSlashes = new List<Billy3pSlashFx>(8);
        GameObject billy3pSlashRoot;
        Mesh billy3pSlashMesh;
        MeshRenderer billy3pSlashMr;

        static readonly List<Vector3> b3pSlashVerts = new List<Vector3>(256);
        static readonly List<Color> b3pSlashCols = new List<Color>(256);
        static readonly List<int> b3pSlashTris = new List<int>(512);

        sealed class KnifeHandProp
        {
            public GameObject Root;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Transform BladeBase, BladeTip;
            public VfxPlayer.BladeRibbon Ribbon;
            public bool WasRibbonEmitting;

            public void EnsureCreated(Transform parent, string name)
            {
                if (Root != null) return;
                Root = new GameObject(name);
                Root.transform.SetParent(parent, false);
                Root.transform.localScale = Vector3.one;
                Filter = Root.AddComponent<MeshFilter>();
                Renderer = Root.AddComponent<MeshRenderer>();
                Renderer.shadowCastingMode = ShadowCastingMode.On;
                Renderer.receiveShadows = true;
                BladeBase = new GameObject("BladeBase").transform;
                BladeBase.SetParent(Root.transform, false);
                BladeBase.localPosition = new Vector3(0f, 0f, 0.04f);
                BladeTip = new GameObject("BladeTip").transform;
                BladeTip.SetParent(Root.transform, false);
                BladeTip.localPosition = new Vector3(0f, 0f, 0.27f);
                if (!billy3pRibbonPrecached) { billy3pRibbonPrecached = true; VfxPlayer.PrecacheWc3Texture("textures/ribbonblur1"); }
                Ribbon = VfxPlayer.CreateBladeRibbon(BladeBase, BladeTip,
                    texturePath: "textures/ribbonblur1", lifeSpan: 0.11f, emissionRate: 140f, alpha: 0.78f, baseLerp: 0f, tipLerp: 1f);
                if (Ribbon != null) { Ribbon.Color = Billy3pLightRibbonColor; Ribbon.Emitting = false; }
                Root.SetActive(false);
            }

            public void Apply(Mesh mesh, Material mat, Vector3 basePos, Vector3 tipPos)
            {
                if (Root == null) return;
                Filter.sharedMesh = mesh;
                Renderer.sharedMaterial = mat;
                if (BladeBase != null) BladeBase.localPosition = basePos;
                if (BladeTip != null) BladeTip.localPosition = tipPos;
            }

            public void Hide()
            {
                if (Root != null && Root.activeSelf) Root.SetActive(false);
                if (Ribbon != null) { Ribbon.Emitting = false; Ribbon.Clear(); }
                WasRibbonEmitting = false;
            }

            public void SyncRibbon(bool wantEmit, bool paused, float timeScale, bool heavy)
            {
                if (Ribbon == null) return;
                bool emit = wantEmit && !paused;
                Ribbon.TimeScale = timeScale;
                if (emit && !WasRibbonEmitting) { Ribbon.Color = heavy ? Billy3pHeavyRibbonColor : Billy3pLightRibbonColor; Ribbon.BreakStrip(); }
                Ribbon.Emitting = emit;
                WasRibbonEmitting = emit;
            }

            public void DestroyProp()
            {
                Hide();
                if (Ribbon != null) { Ribbon.Destroy(); Ribbon = null; }
                if (Root != null) { if (Application.isPlaying) Destroy(Root); else DestroyImmediate(Root); Root = null; }
                Filter = null; Renderer = null; BladeBase = BladeTip = null;
            }
        }

        sealed class BillyThirdPersonKnifeState
        {
            public Renderer[] RevolverRenderers;
            public Transform UpperBody, UpperBody2, Neck, Head;
            public Transform ShoulderR, UpperArmR, ElbowR, WristR, HandTipR;
            public Transform ShoulderL, UpperArmL, ElbowL, WristL, HandTipL;
            public readonly KnifeHandProp RightProp = new KnifeHandProp();
            public readonly KnifeHandProp LeftProp = new KnifeHandProp();
            public FirstPersonKnifeStyle AppliedStyle;
            public FirstPersonKnifeSkin AppliedSkin;
            public bool HasAppliedStyle, SwingHeavy, SwingAlt, BlockedByActing, HasPrevWorldPos;
            public float PoseWeight, PoseElapsed, SwingElapsed, SwingDuration, SmoothedSpeed;
            public Vector3 PrevWorldPos;

            public bool TriggerSwing(bool heavy)
            {
                SwingHeavy = heavy;
                SwingElapsed = 0f;
                SwingDuration = heavy ? Billy3pKnifeHeavySwingDur : Billy3pKnifeLightSwingDur;
                if (!heavy) SwingAlt = !SwingAlt;
                return SwingAlt;
            }

            public void ResetPoseAndRibbon()
            {
                PoseWeight = PoseElapsed = SwingElapsed = SwingDuration = SmoothedSpeed = 0f;
                SwingHeavy = BlockedByActing = HasPrevWorldPos = false;
                RightProp.Hide();
                LeftProp.Hide();
            }
        }

        static bool IsBillyRevolverMeshName(string name) =>
            name == "gun" || name == "cylinder" || name == "cylinder_opener" || name == "hammer" || name == "trigger";

        static bool IsCurvedKnifeStyle(FirstPersonKnifeStyle style) =>
            style == FirstPersonKnifeStyle.Karambit || style == FirstPersonKnifeStyle.Talon;

        static float TargetLengthForKnifeStyle(FirstPersonKnifeStyle style) => style switch
        {
            FirstPersonKnifeStyle.Karambit or FirstPersonKnifeStyle.Talon => 0.29f,
            FirstPersonKnifeStyle.M9Bayonet => 0.36f,
            FirstPersonKnifeStyle.Bowie => 0.40f,
            FirstPersonKnifeStyle.ShadowDaggers => 0.24f,
            _ => 0.34f,
        };

        static void SlerpArm(
            ref Vector3 up, ref Vector3 fo, ref Vector3 bl, ref Vector3 ed,
            Vector3 upTo, Vector3 foTo, Vector3 blTo, Vector3 edTo, float t, bool reverse = false)
        {
            up = reverse ? Vector3.Slerp(upTo, up, t) : Vector3.Slerp(up, upTo, t);
            fo = reverse ? Vector3.Slerp(foTo, fo, t) : Vector3.Slerp(fo, foTo, t);
            bl = reverse ? Vector3.Slerp(blTo, bl, t) : Vector3.Slerp(bl, blTo, t);
            ed = reverse ? Vector3.Slerp(edTo, ed, t) : Vector3.Slerp(ed, edTo, t);
        }

        static Vector3 MirrorX(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        static void EnsureBilly3pKnifeRigBindings(Entry e, BillyLoadoutView bv)
        {
            if (e == null || bv == null) return;
            var st = bv.Knife3p;
            if (e.Renderers != null && st.RevolverRenderers == null)
            {
                var found = new List<Renderer>(5);
                for (int i = 0; i < e.Renderers.Length; i++)
                    if (e.Renderers[i] is Renderer r && r != e.Ring && IsBillyRevolverMeshName(r.name)) found.Add(r);
                st.RevolverRenderers = found.ToArray();
            }
            if (e.Transform == null) return;
            foreach (var tr in e.Transform.GetComponentsInChildren<Transform>(true))
            {
                switch (tr.name)
                {
                    case "UpperBody": if (st.UpperBody == null) st.UpperBody = tr; break;
                    case "UpperBody2": if (st.UpperBody2 == null) st.UpperBody2 = tr; break;
                    case "Neck": if (st.Neck == null) st.Neck = tr; break;
                    case "Head": if (st.Head == null) st.Head = tr; break;
                    case "Shoulder.R": if (st.ShoulderR == null) st.ShoulderR = tr; break;
                    case "Arms.R": if (st.UpperArmR == null) st.UpperArmR = tr; break;
                    case "Elbow.R": if (st.ElbowR == null) st.ElbowR = tr; break;
                    case "Wrist.R": if (st.WristR == null) st.WristR = tr; break;
                    case "HandTip.R": if (st.HandTipR == null) st.HandTipR = tr; break;
                    case "Shoulder.L": if (st.ShoulderL == null) st.ShoulderL = tr; break;
                    case "Arms.L": if (st.UpperArmL == null) st.UpperArmL = tr; break;
                    case "Elbow.L": if (st.ElbowL == null) st.ElbowL = tr; break;
                    case "Wrist.L": if (st.WristL == null) st.WristL = tr; break;
                    case "HandTip.L": if (st.HandTipL == null) st.HandTipL = tr; break;
                }
            }
        }

        static void CleanupBilly3pKnife(BillyLoadoutView bv)
        {
            if (bv == null) return;
            var st = bv.Knife3p;
            st.ResetPoseAndRibbon();
            st.RightProp.DestroyProp();
            st.LeftProp.DestroyProp();
            st.HasAppliedStyle = false;
            st.RevolverRenderers = null;
            st.UpperBody = st.UpperBody2 = st.Neck = st.Head = null;
            st.ShoulderR = st.UpperArmR = st.ElbowR = st.WristR = st.HandTipR = null;
            st.ShoulderL = st.UpperArmL = st.ElbowL = st.WristL = st.HandTipL = null;
        }

        static Mesh TryGetCachedKnifeMesh(FirstPersonKnifeStyle style, out Vector3 bladeBase, out Vector3 bladeTip)
        {
            int idx = BillyFpRigCache.StyleIndex(style);
            if ((uint)idx < Billy3pKnifeStyleCount)
            {
                if (!billy3pKnifeMeshAttempted[idx])
                {
                    billy3pKnifeMeshAttempted[idx] = true;
                    if ((uint)idx < (uint)KnifePrefabPaths.Length)
                        billy3pKnifeMeshes[idx] = BuildCanonicalKnifeMesh(style, KnifePrefabPaths[idx], out billy3pBladeBase[idx], out billy3pBladeTip[idx]);
                }
                if (billy3pKnifeMeshes[idx] != null) { bladeBase = billy3pBladeBase[idx]; bladeTip = billy3pBladeTip[idx]; return billy3pKnifeMeshes[idx]; }
            }
            bladeBase = new Vector3(0f, 0f, 0.04f); bladeTip = new Vector3(0f, 0f, 0.27f);
            return null;
        }

        static Mesh GetOrBuildBilly3pKnifeMesh(FirstPersonKnifeStyle style, out Vector3 bladeBase, out Vector3 bladeTip) =>
            TryGetCachedKnifeMesh(style, out bladeBase, out bladeTip)
            ?? (style != FirstPersonKnifeStyle.M9Bayonet ? TryGetCachedKnifeMesh(FirstPersonKnifeStyle.M9Bayonet, out bladeBase, out bladeTip) : null)
            ?? GetOrBuildFallbackKnifeMesh();

        static bool[] FilterSinglePushDagger(SkinnedMeshRenderer smr, Mesh src, Vector3[] srcVerts)
        {
            // cs2_push Weapon mesh holds two anti-parallel daggers weighted to "weapon_r" and "weapon_l".
            var bones = smr.bones;
            var weights = src.boneWeights;
            if (bones != null && weights != null && weights.Length == srcVerts.Length)
            {
                int rightBone = Array.FindIndex(bones, b => b != null && string.Equals(b.name, "weapon_r", StringComparison.OrdinalIgnoreCase));
                if (rightBone >= 0)
                {
                    var keep = new bool[srcVerts.Length];
                    int kept = 0;
                    for (int i = 0; i < weights.Length; i++)
                        if (weights[i].boneIndex0 == rightBone && weights[i].weight0 > 0.5f) { keep[i] = true; kept++; }
                    if (kept >= 3) return keep;
                }
            }
            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
            for (int i = 0; i < srcVerts.Length; i++) { float z = srcVerts[i].z; if (z < minZ) minZ = z; if (z > maxZ) maxZ = z; }
            float midZ = (minZ + maxZ) * 0.5f;
            var fallback = new bool[srcVerts.Length];
            int count = 0;
            for (int i = 0; i < srcVerts.Length; i++) if (srcVerts[i].z >= midZ) { fallback[i] = true; count++; }
            return count >= 3 ? fallback : null;
        }

        static Mesh BuildCanonicalKnifeMesh(
            FirstPersonKnifeStyle style, string resourcePath,
            out Vector3 bladeBaseLocal, out Vector3 bladeTipLocal)
        {
            bladeBaseLocal = new Vector3(0f, 0f, 0.04f);
            bladeTipLocal = new Vector3(0f, 0f, 0.27f);
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;

            SkinnedMeshRenderer weaponSmr = null;
            foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                if (smr.name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0) { weaponSmr = smr; break; }
                if (weaponSmr == null) weaponSmr = smr;
            }
            var src = weaponSmr != null ? weaponSmr.sharedMesh : null;
            if (src == null || !src.isReadable) return null;

            var srcVerts = src.vertices;
            if (srcVerts == null || srcVerts.Length < 3) return null;
            var srcNorms = src.normals;
            var srcUvs = src.uv;
            var srcTris = src.triangles;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;
            bool[] keepMask = style == FirstPersonKnifeStyle.ShadowDaggers ? FilterSinglePushDagger(weaponSmr, src, srcVerts) : null;

            // All 7 CS2 Weapon meshes share Unity bind-space axes:
            // +Y = pommel/ring/T-handle, -Y = tip, +X = spine, -X = cutting edge/claw, +-Z = blade flat.
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            for (int i = 0; i < srcVerts.Length; i++)
                if (keepMask == null || keepMask[i]) { float y = srcVerts[i].y; if (y < minY) minY = y; if (y > maxY) maxY = y; }
            float spanY = maxY - minY;
            if (spanY <= 1e-5f) return null;

            bool isCurved = IsCurvedKnifeStyle(style);
            float gripFrac = style switch
            {
                FirstPersonKnifeStyle.Karambit or FirstPersonKnifeStyle.Talon => 0.73f,
                FirstPersonKnifeStyle.M9Bayonet or FirstPersonKnifeStyle.Bowie => 0.80f,
                FirstPersonKnifeStyle.ShadowDaggers => 0.83f,
                _ => 0.78f,
            };
            float gripY = minY + spanY * gripFrac, bandHalf = spanY * 0.12f;
            float sumX = 0f, sumZ = 0f, bestRingY = float.NegativeInfinity, bestTipScore = float.PositiveInfinity;
            int bandCount = 0;
            Vector3 ringVert = Vector3.zero, tipVert = Vector3.zero;
            for (int i = 0; i < srcVerts.Length; i++)
            {
                if (keepMask != null && !keepMask[i]) continue;
                var v = srcVerts[i];
                if (Mathf.Abs(v.y - gripY) <= bandHalf) { sumX += v.x; sumZ += v.z; bandCount++; }
                if (isCurved) { if (v.y > bestRingY) { bestRingY = v.y; ringVert = v; } if (v.x + v.y < bestTipScore) { bestTipScore = v.x + v.y; tipVert = v; } }
            }
            Vector3 pivot = bandCount > 0 ? new Vector3(sumX / bandCount, gripY, sumZ / bandCount) : new Vector3(src.bounds.center.x, gripY, src.bounds.center.z);
            float overallLen = isCurved ? (ringVert - tipVert).magnitude : spanY;
            float scale = TargetLengthForKnifeStyle(style) / (overallLen > 1e-5f ? overallLen : spanY);

            int[] remap = null;
            int outCount = srcVerts.Length;
            if (keepMask != null)
            {
                remap = new int[srcVerts.Length]; outCount = 0;
                for (int i = 0; i < srcVerts.Length; i++) remap[i] = keepMask[i] ? outCount++ : -1;
                if (outCount < 3) return null;
            }

            var dstVerts = new Vector3[outCount];
            var dstNorms = hasNorms ? new Vector3[outCount] : null;
            var dstUvs = hasUvs ? new Vector2[outCount] : null;
            float bestMetric = float.NegativeInfinity;
            Vector3 trackedTip = new Vector3(0f, 0f, 0.24f);
            for (int i = 0; i < srcVerts.Length; i++)
            {
                int dstIdx = remap != null ? remap[i] : i;
                if (dstIdx < 0) continue;
                var p = (srcVerts[i] - pivot) * scale;
                // Strict det=+1 rotations so normals & triangle winding never invert.
                Vector3 tv = isCurved ? (Billy3pCurvedGripRot * p) : new Vector3(-p.z, p.x, -p.y);
                dstVerts[dstIdx] = tv;
                float metric = isCurved ? (tv.z - tv.y * 0.65f) : tv.z;
                if (metric > bestMetric) { bestMetric = metric; trackedTip = tv; }
                if (hasNorms)
                {
                    Vector3 n = srcNorms[i], rn = isCurved ? (Billy3pCurvedGripRot * n) : new Vector3(-n.z, n.x, -n.y);
                    dstNorms[dstIdx] = rn.sqrMagnitude > 1e-8f ? rn.normalized : Vector3.up;
                }
                if (hasUvs) dstUvs[dstIdx] = srcUvs[i];
            }

            int[] dstTris = srcTris;
            if (remap != null)
            {
                var triList = new List<int>(srcTris.Length / 2);
                for (int i = 0; i + 2 < srcTris.Length; i += 3)
                {
                    int a = remap[srcTris[i]], b = remap[srcTris[i + 1]], c = remap[srcTris[i + 2]];
                    if (a >= 0 && b >= 0 && c >= 0) { triList.Add(a); triList.Add(b); triList.Add(c); }
                }
                if (triList.Count < 3) return null;
                dstTris = triList.ToArray();
            }

            bladeBaseLocal = isCurved ? new Vector3(0f, trackedTip.y * 0.45f, trackedTip.z * 0.25f) : new Vector3(0f, 0f, Mathf.Max(0.12f, trackedTip.z) * 0.18f);
            bladeTipLocal = isCurved ? new Vector3(0f, trackedTip.y, trackedTip.z) : new Vector3(0f, 0f, Mathf.Max(0.12f, trackedTip.z));

            var mesh = new Mesh { name = "Billy3pKnife_" + style, hideFlags = HideFlags.HideAndDontSave };
            HookBilly3pKnifeReload();
            if (dstVerts.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = dstVerts;
            if (dstNorms != null) mesh.normals = dstNorms;
            if (dstUvs != null) mesh.uv = dstUvs;
            mesh.triangles = dstTris;
            if (dstNorms == null) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(markNoLongerReadable: true);
            return mesh;
        }

        static Mesh GetOrBuildFallbackKnifeMesh()
        {
            if (billy3pFallbackKnifeMesh != null) return billy3pFallbackKnifeMesh;
            HookBilly3pKnifeReload();
            var m = new Mesh { name = "Billy3pKnifeFallback", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, -0.07f), new Vector3(0f, 0.020f, 0.03f), new Vector3(0f, -0.024f, 0.03f),
                new Vector3(0.008f, 0f, 0.03f), new Vector3(-0.008f, 0f, 0.03f), new Vector3(0f, 0.005f, 0.27f),
            };
            m.triangles = new[] { 0, 1, 3, 0, 3, 2, 0, 2, 4, 0, 4, 1, 1, 5, 3, 3, 5, 2, 2, 5, 4, 4, 5, 1 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return billy3pFallbackKnifeMesh = m;
        }

        static Material GetOrUpdateBilly3pKnifeMaterial(FirstPersonKnifeStyle style, FirstPersonKnifeSkin skin)
        {
            var key = (style, skin);
            if (billy3pKnifeMaterials.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Shader>("HeroLitTwoSided")
                ?? Shader.Find("Fbt/HeroLitTwoSided")
                ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;

            HookBilly3pKnifeReload();
            var m = new Material(shader) { name = $"Billy3pKnifeMat_{style}_{skin}", hideFlags = HideFlags.HideAndDontSave };
            var tex = EnsureBillyFpRigs().GetKnifeTexture(style, skin);
            var mp = KnifeBladeMatParamsFor(skin);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1.08f, 1.10f, 1.14f, 1f));
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mp.x);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", mp.y);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", new Color(0.22f, 0.24f, 0.28f, 1f));
            }
            billy3pKnifeMaterials[key] = m;
            return m;
        }

        void EnsureBilly3pKnifeProp(BillyThirdPersonKnifeState st, int entryIndex, FirstPersonKnifeStyle style, FirstPersonKnifeSkin skin)
        {
            bool isDual = style == FirstPersonKnifeStyle.ShadowDaggers;
            bool needApply = !st.HasAppliedStyle || st.AppliedStyle != style || st.AppliedSkin != skin
                || st.RightProp.Root == null || (isDual && st.LeftProp.Root == null);
            st.RightProp.EnsureCreated(transform, $"Billy3pKnife {entryIndex}");
            if (isDual) st.LeftProp.EnsureCreated(transform, $"Billy3pKnifeL {entryIndex}");
            else st.LeftProp.Hide();
            if (!needApply) return;

            st.HasAppliedStyle = true; st.AppliedStyle = style; st.AppliedSkin = skin;
            var mesh = GetOrBuildBilly3pKnifeMesh(style, out var basePos, out var tipPos);
            var mat = GetOrUpdateBilly3pKnifeMaterial(style, skin);
            st.RightProp.Apply(mesh, mat, basePos, tipPos);
            if (isDual) st.LeftProp.Apply(mesh, mat, basePos, tipPos);
        }

        static void PlaceBilly3pHandProp(
            KnifeHandProp prop, Transform root, Transform wrist, Transform handTip, float fistLerp, bool isLeft,
            float poseWeight, Vector3 posedBladeDir, Vector3 posedBladeEdge,
            bool ribbonActive, bool paused, float timeScale, bool heavy)
        {
            if (prop.Root == null) return;
            Vector3 pos;
            Quaternion fallbackRot;
            if (wrist != null)
            {
                pos = handTip != null ? Vector3.Lerp(wrist.position, handTip.position, fistLerp) : wrist.position;
                Vector3 handFwd = handTip != null && (handTip.position - wrist.position).sqrMagnitude > 1e-6f
                    ? (handTip.position - wrist.position).normalized : root.forward;
                Vector3 refUp = Vector3.ProjectOnPlane(root.up, handFwd);
                fallbackRot = Quaternion.LookRotation(handFwd, (refUp.sqrMagnitude < 1e-4f ? root.right : refUp).normalized);
            }
            else { pos = root.position + Vector3.up * 1.12f + root.right * (isLeft ? -0.22f : 0.22f) + root.forward * 0.26f; fallbackRot = root.rotation; }

            Quaternion rot = fallbackRot;
            if (poseWeight > 0.001f && posedBladeDir.sqrMagnitude > 1e-6f)
            {
                var bladeFwd = posedBladeDir.normalized;
                var bladeUp = Vector3.ProjectOnPlane(posedBladeEdge, bladeFwd);
                if (bladeUp.sqrMagnitude < 1e-4f) bladeUp = Vector3.ProjectOnPlane(Vector3.up, bladeFwd);
                var posedRot = Quaternion.LookRotation(bladeFwd, (bladeUp.sqrMagnitude < 1e-4f ? root.right : bladeUp).normalized);
                float pw = Smooth01(poseWeight);
                rot = pw >= 0.999f ? posedRot : Quaternion.Slerp(fallbackRot, posedRot, pw);
            }

            pos -= (rot * Vector3.up) * 0.010f; // Seat handle snugly into palm center.
            prop.Root.transform.SetPositionAndRotation(pos, rot);
            prop.Root.transform.localScale = Vector3.one;
            if (!prop.Root.activeSelf) prop.Root.SetActive(true);
            prop.SyncRibbon(ribbonActive, paused, timeScale, heavy);
        }

        void StepBillyThirdPersonKnifeLateUpdate(Entry e, BillyLoadoutView bv, int entryIndex)
        {
            if (e == null || bv == null) return;
            bv.EnsureAttachments(e);
            var st = bv.Knife3p;
            var unit = e.CurrentUnit;
            bool alive = unit != null && unit.IsAlive;
            bool knifeEquipped = alive && Simulation.IsFirstPersonSecondaryWeapon(unit);
            bool unitVisible = alive && !e.HiddenByFog && !e.MeshHidden && e.Transform != null && e.Transform.gameObject.activeSelf;

            bool showRevolver = !e.MeshHidden && !knifeEquipped;
            if (st.RevolverRenderers != null)
                for (int i = 0; i < st.RevolverRenderers.Length; i++)
                    if (st.RevolverRenderers[i] is Renderer r && r.enabled != showRevolver) r.enabled = showRevolver;

            float dt = wasWorldPaused || unit == null ? 0f : Mathf.Min(frameDt, 0.05f) * unit.TimeScale;
            if (e.Transform != null && unitVisible)
            {
                var curPos = e.Transform.position;
                if (st.HasPrevWorldPos && dt > 1e-4f)
                {
                    var d = curPos - st.PrevWorldPos; d.y = 0f;
                    st.SmoothedSpeed = Mathf.Lerp(st.SmoothedSpeed, d.sqrMagnitude < 9f ? Mathf.Sqrt(d.sqrMagnitude) / dt : 0f, 1f - Mathf.Exp(-14f * dt));
                }
                else if (!st.HasPrevWorldPos) st.SmoothedSpeed = 0f;
                st.PrevWorldPos = curPos; st.HasPrevWorldPos = true;
            }
            else { st.HasPrevWorldPos = false; st.SmoothedSpeed = 0f; }

            bool hardResetPose = !unitVisible || !alive || unit.IsStunned || unit.Dash != null || unit.Casting != null;
            bool canSwing = knifeEquipped && !hardResetPose;
            if (!canSwing) st.SwingDuration = st.SwingElapsed = 0f;
            else if (st.SwingDuration > 0f && (st.SwingElapsed += dt) >= st.SwingDuration) st.SwingDuration = st.SwingElapsed = 0f;

            bool wantPose = canSwing && (!st.BlockedByActing || st.SwingDuration > 0f);
            if (hardResetPose) st.PoseWeight = 0f;
            else if (wantPose) st.PoseWeight = dt > 0f ? Mathf.MoveTowards(st.PoseWeight, 1f, dt / Billy3pKnifePoseBlendTime) : Mathf.Max(st.PoseWeight, 1f);
            else if (st.PoseWeight > 0f) st.PoseWeight = dt > 0f ? Mathf.MoveTowards(st.PoseWeight, 0f, dt / Billy3pKnifePoseBlendTime) : 0f;
            st.PoseElapsed = st.PoseWeight > 0.001f ? st.PoseElapsed + dt : 0f;

            var style = GameSettings.Current.FirstPersonKnife;
            bool isDual = style == FirstPersonKnifeStyle.ShadowDaggers;
            Vector3 posedBladeDir = default, posedBladeEdge = default, posedBladeDirL = default, posedBladeEdgeL = default;
            bool ribbonActive = false, ribbonActiveL = false;
            if (st.PoseWeight > 0.001f && e.Transform != null)
                ApplyBilly3pKnifePose(e.Transform, st, style,
                    out posedBladeDir, out posedBladeEdge, out ribbonActive,
                    out posedBladeDirL, out posedBladeEdgeL, out ribbonActiveL);

            bool showKnife = unitVisible && knifeEquipped && !(e.UsingTranslucentMaterials && e.RenderedAlpha < 0.55f);
            if (!showKnife) { st.RightProp.Hide(); st.LeftProp.Hide(); return; }

            EnsureBilly3pKnifeProp(st, entryIndex, style, GameSettings.Current.FirstPersonKnifeSkin);
            float fistLerp = isDual ? 0.54f : (IsCurvedKnifeStyle(style) ? 0.42f : 0.44f);
            PlaceBilly3pHandProp(st.RightProp, e.Transform, st.WristR, st.HandTipR, fistLerp, isLeft: false,
                st.PoseWeight, posedBladeDir, posedBladeEdge, ribbonActive, wasWorldPaused, unit.TimeScale, st.SwingHeavy);
            if (isDual)
                PlaceBilly3pHandProp(st.LeftProp, e.Transform, st.WristL, st.HandTipL, fistLerp, isLeft: true,
                    st.PoseWeight, posedBladeDirL, posedBladeEdgeL, ribbonActiveL, wasWorldPaused, unit.TimeScale, st.SwingHeavy);
        }

        static void AimBillyLimb(Transform bone, Transform childBone, Vector3 desiredWorldDir, float weight, Vector3 fallbackAxis)
        {
            if (bone == null || childBone == null || weight <= 0.001f || desiredWorldDir.sqrMagnitude < 1e-6f) return;
            Vector3 cur = childBone.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            Vector3 from = cur.normalized, to = desiredWorldDir.normalized;
            Quaternion delta;
            if (Vector3.Dot(from, to) < -0.985f)
            {
                Vector3 axis = Vector3.ProjectOnPlane(fallbackAxis, from);
                if (axis.sqrMagnitude < 1e-5f) axis = Vector3.ProjectOnPlane(Vector3.up, from);
                delta = Quaternion.AngleAxis(180f, (axis.sqrMagnitude < 1e-5f ? Vector3.right : axis).normalized);
            }
            else delta = Quaternion.FromToRotation(from, to);

            if (weight < 0.999f) delta = Quaternion.Slerp(Quaternion.identity, delta, weight);
            bone.rotation = delta * bone.rotation;
        }

        static void ApplyBilly3pKnifePose(
            Transform root, BillyThirdPersonKnifeState st, FirstPersonKnifeStyle style,
            out Vector3 bladeDirWorld, out Vector3 bladeEdgeWorld, out bool ribbonActive,
            out Vector3 bladeDirWorldL, out Vector3 bladeEdgeWorldL, out bool ribbonActiveL)
        {
            float w = Smooth01(st.PoseWeight);
            var rr = root.rotation;
            var rootRight = rr * Vector3.right;
            bool isDual = style == FirstPersonKnifeStyle.ShadowDaggers;
            bool isCurved = IsCurvedKnifeStyle(style);
            ribbonActive = ribbonActiveL = false;

            // Tucked athletic ready stance (70-85 deg elbow bend near waist/ribs) blending into natural stride pump.
            float moveFrac = Mathf.Clamp01(st.SmoothedSpeed / 3.4f);
            float idleBreath = Mathf.Sin(st.PoseElapsed * 2.4f) * (1f - moveFrac);
            float runSin = Mathf.Sin(st.PoseElapsed * 12.5f);

            float ubPitch = Mathf.Lerp(2.0f, 6.0f, moveFrac), ubYaw = 0f;
            float ub2Pitch = Mathf.Lerp(5.0f + 1.2f * idleBreath, 10.0f, moveFrac);
            float ub2Yaw = isDual ? -6.0f * runSin * moveFrac : Mathf.Lerp(11.0f, 5.0f - 7.0f * runSin, moveFrac);
            float shRPitch = Mathf.Lerp(1.5f, 4.0f, moveFrac), shRYaw = isDual ? 0f : Mathf.Lerp(4.0f, 2.0f, moveFrac);
            float shLPitch = isDual ? shRPitch : 0f, shLYaw = 0f;

            Vector3 idleUpR = new Vector3(isDual ? 0.16f : 0.14f, (isDual ? -0.88f : -0.94f) + 0.015f * idleBreath, 0.28f).normalized;
            Vector3 idleFoR = new Vector3(-0.18f, -0.10f + 0.025f * idleBreath, 0.98f).normalized;
            Vector3 runUpR = new Vector3(0.16f, -0.86f + 0.06f * runSin, 0.10f + 0.35f * runSin).normalized;
            Vector3 runFoR = new Vector3(-0.08f - 0.08f * runSin, -0.18f + 0.18f * runSin, 0.96f).normalized;
            Vector3 upperR = Vector3.Slerp(idleUpR, runUpR, moveFrac);
            Vector3 foreR = Vector3.Slerp(idleFoR, runFoR, moveFrac);
            Vector3 idleBladeR = isCurved
                ? new Vector3(-0.20f, 0.04f + 0.02f * idleBreath, 0.98f).normalized
                : new Vector3(-0.26f, 0.07f + 0.02f * idleBreath, 0.96f).normalized;
            Vector3 bladeLocal = Vector3.Slerp(idleBladeR, (runFoR + new Vector3(-0.08f, -0.07f, 0.12f)).normalized, moveFrac);
            Vector3 edgeLocal = new Vector3(0.28f, 0.95f, 0.04f).normalized;

            float leftArmWeight = isDual ? 1f : 0f;
            Vector3 runUpL = new Vector3(-0.16f, -0.86f - 0.06f * runSin, 0.10f - 0.35f * runSin).normalized;
            Vector3 runFoL = new Vector3(0.08f - 0.08f * runSin, -0.18f - 0.18f * runSin, 0.96f).normalized;
            Vector3 upperL = isDual ? Vector3.Slerp(MirrorX(idleUpR), runUpL, moveFrac) : B3pSlashUpLA;
            Vector3 foreL = isDual ? Vector3.Slerp(MirrorX(idleFoR), runFoL, moveFrac) : B3pSlashFoLA;
            Vector3 bladeLocalL = isDual
                ? Vector3.Slerp(MirrorX(idleBladeR), (runFoL + new Vector3(0.08f, -0.07f, 0.12f)).normalized, moveFrac)
                : MirrorX(bladeLocal);
            Vector3 edgeLocalL = MirrorX(edgeLocal);

            if (st.SwingDuration > 0.001f)
            {
                float u = Mathf.Clamp01(st.SwingElapsed / st.SwingDuration);
                if (!st.SwingHeavy)
                {
                    // Light Slash (0.34s): alternating diagonal cuts (and alternating R/L hands for Shadow Daggers).
                    bool bh = !isDual && st.SwingAlt;
                    bool leftStrike = isDual && st.SwingAlt;
                    var arc = bh ? B3pBackhandArc : B3pForehandArc;
                    float yawSign = (bh || leftStrike) ? -1f : 1f;
                    float yawStart = (isDual ? 24f : 26f) * yawSign, yawEnd = (isDual ? -28f : -30f) * yawSign;
                    float shStart = 14f * yawSign, shEnd = -18f * yawSign;

                    Vector3 sUp = leftStrike ? MirrorX(upperL) : upperR, sFo = leftStrike ? MirrorX(foreL) : foreR;
                    Vector3 sBl = leftStrike ? MirrorX(bladeLocalL) : bladeLocal, sEd = leftStrike ? MirrorX(edgeLocalL) : edgeLocal;
                    Vector3 gUp = leftStrike ? upperR : MirrorX(upperL), gFo = leftStrike ? foreR : MirrorX(foreL);
                    float sShPitch = leftStrike ? shLPitch : shRPitch, sShYaw = leftStrike ? shLYaw : shRYaw;
                    bool strikeRibbon = false;

                    if (u < 0.14f)
                    {
                        float p = Smooth01(u / 0.14f);
                        ub2Pitch = Mathf.Lerp(ub2Pitch, 8f, p); ub2Yaw = Mathf.Lerp(ub2Yaw, yawStart, p); sShYaw = Mathf.Lerp(sShYaw, shStart, p);
                        SlerpArm(ref sUp, ref sFo, ref sBl, ref sEd, arc.UpA, arc.FoA, arc.BlA, arc.Edge, p);
                        if (isDual) { gUp = Vector3.Slerp(gUp, B3pDualGuardUpR, p); gFo = Vector3.Slerp(gFo, B3pDualGuardFoR, p); }
                        else leftArmWeight = 0.45f * p;
                    }
                    else if (u < 0.44f)
                    {
                        float s = Smooth01((u - 0.14f) / 0.30f);
                        ubPitch = Mathf.Lerp(3f, 7f, Mathf.Sin(s * Mathf.PI)); ub2Pitch = Mathf.Lerp(8f, 13f, Mathf.Sin(s * Mathf.PI * 0.85f));
                        ub2Yaw = Mathf.Lerp(yawStart, yawEnd, s); sShPitch = 7f; sShYaw = Mathf.Lerp(shStart, shEnd, s);
                        sUp = SlerpArc3(arc.UpA, arc.UpM, arc.UpB, s); sFo = SlerpArc3(arc.FoA, arc.FoM, arc.FoB, s);
                        sBl = SlerpArc3(arc.BlA, arc.BlM, arc.BlB, s); sEd = arc.Edge; strikeRibbon = true;
                        if (isDual) { gUp = B3pDualGuardUpR; gFo = B3pDualGuardFoR; }
                        else { leftArmWeight = 0.60f; upperL = Vector3.Slerp(B3pSlashUpLA, B3pSlashUpLB, bh ? 1f - s : s); foreL = Vector3.Slerp(B3pSlashFoLA, B3pSlashFoLB, bh ? 1f - s : s); }
                    }
                    else
                    {
                        float r = Smooth01((u - 0.44f) / 0.56f);
                        ub2Pitch = Mathf.Lerp(10f, ub2Pitch, r); ub2Yaw = Mathf.Lerp(yawEnd, ub2Yaw, r);
                        sShPitch = Mathf.Lerp(7f, sShPitch, r); sShYaw = Mathf.Lerp(shEnd, sShYaw, r);
                        SlerpArm(ref sUp, ref sFo, ref sBl, ref sEd, arc.UpB, arc.FoB, arc.BlB, arc.Edge, r, reverse: true);
                        strikeRibbon = u < 0.50f;
                        if (isDual) { gUp = Vector3.Slerp(B3pDualGuardUpR, gUp, r); gFo = Vector3.Slerp(B3pDualGuardFoR, gFo, r); }
                        else { leftArmWeight = 0.60f * (1f - r); upperL = bh ? B3pSlashUpLA : B3pSlashUpLB; foreL = bh ? B3pSlashFoLA : B3pSlashFoLB; }
                    }

                    if (leftStrike)
                    {
                        shLPitch = sShPitch; shLYaw = sShYaw; ribbonActiveL = strikeRibbon;
                        upperL = MirrorX(sUp); foreL = MirrorX(sFo); bladeLocalL = MirrorX(sBl); edgeLocalL = MirrorX(sEd);
                        upperR = gUp; foreR = gFo; bladeLocal = Vector3.Slerp(gFo, bladeLocal, 0.35f);
                    }
                    else
                    {
                        shRPitch = sShPitch; shRYaw = sShYaw; ribbonActive = strikeRibbon;
                        upperR = sUp; foreR = sFo; bladeLocal = sBl; edgeLocal = sEd;
                        if (isDual) { upperL = MirrorX(gUp); foreL = MirrorX(gFo); bladeLocalL = Vector3.Slerp(foreL, bladeLocalL, 0.35f); }
                    }
                }
                else
                {
                    // Heavy Stab (0.52s): coiled pullback (0..0.22) -> explosive lunge thrust (0.22..0.48) -> recoil (0.48..1.00).
                    float shWind = isDual ? 12f : 16f, shHit = isDual ? -12f : -20f;
                    if (u < 0.22f)
                    {
                        float p = Smooth01(u / 0.22f);
                        ubPitch = Mathf.Lerp(ubPitch, -3f, p); ubYaw = isDual ? 0f : Mathf.Lerp(0f, 10f, p);
                        ub2Pitch = Mathf.Lerp(ub2Pitch, -5f, p); ub2Yaw = isDual ? 0f : Mathf.Lerp(ub2Yaw, 30f, p);
                        shRPitch = Mathf.Lerp(shRPitch, -10f, p); shRYaw = Mathf.Lerp(shRYaw, shWind, p);
                        SlerpArm(ref upperR, ref foreR, ref bladeLocal, ref edgeLocal, B3pStabUpWind, B3pStabFoWind, B3pStabBlWind, B3pStabEdWind, p);
                        if (isDual)
                        {
                            shLPitch = shRPitch; shLYaw = -shRYaw;
                            SlerpArm(ref upperL, ref foreL, ref bladeLocalL, ref edgeLocalL, MirrorX(B3pStabUpWind), MirrorX(B3pStabFoWind), MirrorX(B3pStabBlWind), MirrorX(B3pStabEdWind), p);
                        }
                        else { leftArmWeight = 0.68f * p; upperL = B3pStabUpLWind; foreL = B3pStabFoLWind; }
                        ribbonActive = u >= 0.18f; ribbonActiveL = isDual && ribbonActive;
                    }
                    else if (u < 0.48f)
                    {
                        float thrust = Smooth01((u - 0.22f) / 0.16f), drive = Smooth01((u - 0.38f) / 0.10f);
                        ubPitch = Mathf.Lerp(-3f, 10f, thrust) + drive * 1.5f; ubYaw = isDual ? 0f : Mathf.Lerp(10f, -10f, thrust);
                        ub2Pitch = Mathf.Lerp(-5f, isDual ? 18f : 16f, thrust) + drive * 1.5f; ub2Yaw = isDual ? 0f : Mathf.Lerp(30f, -26f, thrust);
                        shRPitch = Mathf.Lerp(-10f, 10f, thrust); shRYaw = Mathf.Lerp(shWind, shHit, thrust);
                        upperR = B3pStabUpWind; foreR = B3pStabFoWind; bladeLocal = B3pStabBlWind; edgeLocal = B3pStabEdWind;
                        SlerpArm(ref upperR, ref foreR, ref bladeLocal, ref edgeLocal, B3pStabUpHit, B3pStabFoHit, B3pStabBlHit, B3pStabEdHit, thrust);
                        if (isDual) { shLPitch = shRPitch; shLYaw = -shRYaw; upperL = MirrorX(upperR); foreL = MirrorX(foreR); bladeLocalL = MirrorX(bladeLocal); edgeLocalL = MirrorX(edgeLocal); }
                        else { leftArmWeight = 0.80f; upperL = Vector3.Slerp(B3pStabUpLWind, B3pStabUpLHit, thrust); foreL = Vector3.Slerp(B3pStabFoLWind, B3pStabFoLHit, thrust); }
                        ribbonActive = u <= 0.45f; ribbonActiveL = isDual && ribbonActive;
                    }
                    else
                    {
                        float r = Smooth01((u - 0.48f) / 0.52f);
                        ubPitch = Mathf.Lerp(11.5f, ubPitch, r); ubYaw = isDual ? 0f : Mathf.Lerp(-10f, 0f, r);
                        ub2Pitch = Mathf.Lerp(isDual ? 19.5f : 17.5f, ub2Pitch, r); ub2Yaw = isDual ? 0f : Mathf.Lerp(-26f, ub2Yaw, r);
                        shRPitch = Mathf.Lerp(10f, shRPitch, r); shRYaw = Mathf.Lerp(shHit, shRYaw, r);
                        SlerpArm(ref upperR, ref foreR, ref bladeLocal, ref edgeLocal, B3pStabUpHit, B3pStabFoHit, B3pStabBlHit, B3pStabEdHit, r, reverse: true);
                        if (isDual)
                        {
                            shLPitch = shRPitch; shLYaw = Mathf.Lerp(-shHit, shLYaw, r);
                            SlerpArm(ref upperL, ref foreL, ref bladeLocalL, ref edgeLocalL, MirrorX(B3pStabUpHit), MirrorX(B3pStabFoHit), MirrorX(B3pStabBlHit), MirrorX(B3pStabEdHit), r, reverse: true);
                        }
                        else { leftArmWeight = 0.80f * (1f - r); upperL = B3pStabUpLHit; foreL = B3pStabFoLHit; }
                    }
                }
            }

            Vector3 handR = Vector3.Slerp(foreR, bladeLocal, 0.40f).normalized;
            Vector3 handL = Vector3.Slerp(foreL, bladeLocalL, 0.40f).normalized;

            if (Mathf.Abs(ubPitch) > 0.05f || Mathf.Abs(ubYaw) > 0.05f) RotateInRootSpace(st.UpperBody, root, ubPitch * w, ubYaw * w, 0f);
            if (Mathf.Abs(ub2Pitch) > 0.05f || Mathf.Abs(ub2Yaw) > 0.05f) RotateInRootSpace(st.UpperBody2, root, ub2Pitch * w, ub2Yaw * w, 0f);
            float totalPitch = ubPitch + ub2Pitch, totalYaw = ubYaw + ub2Yaw;
            if (Mathf.Abs(totalPitch) > 0.05f || Mathf.Abs(totalYaw) > 0.05f)
            {
                RotateInRootSpace(st.Neck, root, -totalPitch * 0.30f * w, -totalYaw * 0.38f * w, 0f);
                RotateInRootSpace(st.Head, root, -totalPitch * 0.54f * w, -totalYaw * 0.58f * w, 0f);
            }
            if (Mathf.Abs(shRPitch) > 0.05f || Mathf.Abs(shRYaw) > 0.05f) RotateInRootSpace(st.ShoulderR, root, shRPitch * w, shRYaw * w, 0f);
            AimBillyLimb(st.UpperArmR, st.ElbowR, rr * upperR, w, rootRight);
            AimBillyLimb(st.ElbowR, st.WristR, rr * foreR, w, rootRight);
            AimBillyLimb(st.WristR, st.HandTipR, rr * handR, w, rootRight);

            float lw = leftArmWeight * w;
            if (lw > 0.001f)
            {
                if (Mathf.Abs(shLPitch) > 0.05f || Mathf.Abs(shLYaw) > 0.05f) RotateInRootSpace(st.ShoulderL, root, shLPitch * lw, shLYaw * lw, 0f);
                AimBillyLimb(st.UpperArmL, st.ElbowL, rr * upperL, lw, -rootRight);
                AimBillyLimb(st.ElbowL, st.WristL, rr * foreL, lw, -rootRight);
                if (isDual) AimBillyLimb(st.WristL, st.HandTipL, rr * handL, lw, -rootRight);
            }

            bladeDirWorld = (rr * bladeLocal).normalized;
            bladeEdgeWorld = (rr * edgeLocal).normalized;
            bladeDirWorldL = (rr * bladeLocalL).normalized;
            bladeEdgeWorldL = (rr * edgeLocalL).normalized;
        }

        // ---------------------------------------------------------------------
        // 3rd-Person Readable Slash Arc & Heavy Stab Thrust VFX (shared dynamic mesh)
        // ---------------------------------------------------------------------

        static Material EnsureBilly3pSlashMaterial()
        {
            if (billy3pSlashMat != null) return billy3pSlashMat;
            HookBilly3pKnifeReload();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null)
            {
                var mat = new Material(shader) { name = "Billy3pKnifeSlashMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3062 };
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.One);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", (float)CullMode.Off);
                mat.SetColor("_BaseColor", Color.white);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                return billy3pSlashMat = mat;
            }
            var fallback = Shader.Find("Sprites/Default");
            return fallback != null
                ? billy3pSlashMat = new Material(fallback) { name = "Billy3pKnifeSlashFallbackMat", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3062 }
                : null;
        }

        void EnsureBilly3pSlashRenderer()
        {
            if (billy3pSlashRoot != null) return;
            var mat = EnsureBilly3pSlashMaterial();
            if (mat == null) return;
            billy3pSlashRoot = new GameObject("Billy3pKnifeSlashFx");
            billy3pSlashRoot.transform.SetParent(transform, false);
            billy3pSlashRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            billy3pSlashMesh = new Mesh { name = "Billy3pKnifeSlashMesh", hideFlags = HideFlags.HideAndDontSave };
            billy3pSlashMesh.MarkDynamic();
            billy3pSlashRoot.AddComponent<MeshFilter>().sharedMesh = billy3pSlashMesh;
            var mr = billy3pSlashRoot.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; mr.allowOcclusionWhenDynamic = false;
            billy3pSlashMr = mr;
            billy3pSlashRoot.SetActive(false);
        }

        void SpawnBillyThirdPersonKnifeSlashFx(Entry e, Unit unit, Vector3 facingWorld, bool heavy, bool alt)
        {
            if (e == null || e.Transform == null || unit == null) return;
            EnsureBilly3pSlashRenderer();
            if (billy3pSlashRoot == null) return;
            if (billy3pSlashes.Count >= MaxBilly3pSlashes) billy3pSlashes.RemoveAt(0);
            var fwd = facingWorld; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-5f) { fwd = e.Transform.forward; fwd.y = 0f; }
            fwd = fwd.sqrMagnitude > 1e-5f ? fwd.normalized : Vector3.forward;
            billy3pSlashes.Add(new Billy3pSlashFx
            {
                UnitId = unit.Id, OriginWorld = e.Transform.position, FacingWorld = fwd,
                Elapsed = 0f, Delay = heavy ? 0.11f : 0.045f, Duration = heavy ? 0.22f : 0.19f, Heavy = heavy, Alt = alt,
            });
        }

        void StepBilly3pSlashFx(bool worldPaused)
        {
            if (billy3pSlashes.Count == 0) { if (billy3pSlashRoot != null && billy3pSlashRoot.activeSelf) billy3pSlashRoot.SetActive(false); return; }
            if (billy3pSlashRoot == null || billy3pSlashMesh == null) { billy3pSlashes.Clear(); return; }

            float baseDt = worldPaused ? 0f : Mathf.Min(frameDt, 0.05f);
            b3pSlashVerts.Clear(); b3pSlashCols.Clear(); b3pSlashTris.Clear();
            Vector3 bMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), bMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int i = billy3pSlashes.Count - 1; i >= 0; i--)
            {
                var fx = billy3pSlashes[i];
                if (baseDt > 0f) fx.Elapsed += baseDt * ResolveUnitClock(fx.UnitId);
                bool hidden = false;
                if ((uint)fx.UnitId < (uint)entries.Count && entries[fx.UnitId] is Entry ue)
                {
                    if (ue.HiddenByFog || ue.MeshHidden || ue.CurrentUnit == null || !ue.CurrentUnit.IsAlive) hidden = true;
                    else if (ue.Transform != null) fx.OriginWorld = ue.Transform.position;
                }
                if (hidden || fx.Elapsed >= fx.Delay + fx.Duration) { billy3pSlashes.RemoveAt(i); continue; }
                billy3pSlashes[i] = fx;
                if (fx.Elapsed < fx.Delay) continue;
                float u = Mathf.Clamp01((fx.Elapsed - fx.Delay) / fx.Duration);
                if (fx.Heavy) EmitBilly3pHeavyStabMesh(in fx, u, ref bMin, ref bMax);
                else EmitBilly3pLightSlashMesh(in fx, u, ref bMin, ref bMax);
            }

            billy3pSlashMesh.Clear(false);
            if (b3pSlashVerts.Count < 3 || b3pSlashTris.Count < 3) { if (billy3pSlashRoot.activeSelf) billy3pSlashRoot.SetActive(false); return; }
            billy3pSlashMesh.SetVertices(b3pSlashVerts); billy3pSlashMesh.SetColors(b3pSlashCols);
            billy3pSlashMesh.SetTriangles(b3pSlashTris, 0, calculateBounds: false);
            billy3pSlashMesh.bounds = new Bounds((bMin + bMax) * 0.5f, Vector3.Max(bMax - bMin, Vector3.zero) + Vector3.one);
            if (billy3pSlashMr != null) billy3pSlashMr.enabled = true;
            if (!billy3pSlashRoot.activeSelf) billy3pSlashRoot.SetActive(true);
        }

        static void AddBilly3pVert(Vector3 pos, Color col, ref Vector3 bMin, ref Vector3 bMax)
        {
            bMin = Vector3.Min(bMin, pos); bMax = Vector3.Max(bMax, pos);
            b3pSlashVerts.Add(pos); b3pSlashCols.Add(col);
        }

        static void AddBilly3pQuad(int a, int b, int c, int d)
        {
            b3pSlashTris.Add(a); b3pSlashTris.Add(b); b3pSlashTris.Add(c);
            b3pSlashTris.Add(a); b3pSlashTris.Add(c); b3pSlashTris.Add(d);
        }

        static void EmitBilly3pLightSlashMesh(in Billy3pSlashFx fx, float u, ref Vector3 bMin, ref Vector3 bMax)
        {
            const int segs = 16;
            float sweepHead = Mathf.Clamp01(u / 0.50f); sweepHead = 1f - (1f - sweepHead) * (1f - sweepHead);
            float sweepTail = Mathf.Clamp01((u - 0.16f) / 0.84f); sweepTail *= sweepTail;
            if (sweepHead - sweepTail <= 0.02f) return;

            float fade = (1f - u) * Mathf.Clamp01(u / 0.10f);
            var basis = Quaternion.LookRotation(fx.FacingWorld, Vector3.up) * Quaternion.Euler(0f, 0f, fx.Alt ? -14f : 14f);
            var center = fx.OriginWorld + Vector3.up * 1.14f + fx.FacingWorld * 0.16f;
            float startDeg = fx.Alt ? -64f : 64f, endDeg = fx.Alt ? 64f : -64f;
            float innerR = Mathf.Lerp(0.28f, 0.42f, u), outerR = Mathf.Lerp(0.56f, 0.68f, u);
            int baseVert = b3pSlashVerts.Count;
            for (int k = 0; k <= segs; k++)
            {
                float frac = (float)k / segs, ang = Mathf.Lerp(startDeg, endDeg, Mathf.Lerp(sweepTail, sweepHead, frac)) * Mathf.Deg2Rad;
                var dir = basis * new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                float env = Mathf.Max(0f, Mathf.Sin(frac * Mathf.PI)), a = Mathf.Pow(env, 0.5f) * fade;
                float rIn = Mathf.Lerp(outerR, innerR, Mathf.Pow(env, 0.55f) * Mathf.Lerp(0.35f, 1.0f, frac));
                AddBilly3pVert(center + dir * rIn, new Color(0.45f, 0.72f, 0.92f, 0f), ref bMin, ref bMax);
                AddBilly3pVert(center + dir * Mathf.Lerp(rIn, outerR, 0.72f), new Color(0.70f, 0.84f, 0.94f, 0.26f * a), ref bMin, ref bMax);
                AddBilly3pVert(center + dir * outerR, new Color(0.88f, 0.92f, 0.96f, 0.42f * a), ref bMin, ref bMax);
                if (k > 0) { int p = baseVert + (k - 1) * 3, c = baseVert + k * 3; AddBilly3pQuad(p, c, c + 1, p + 1); AddBilly3pQuad(p + 1, c + 1, c + 2, p + 2); }
            }
        }

        static void EmitBilly3pHeavyStabMesh(in Billy3pSlashFx fx, float u, ref Vector3 bMin, ref Vector3 bMax)
        {
            float lunge = Mathf.Clamp01(u / 0.36f); lunge = 1f - (1f - lunge) * (1f - lunge);
            float fade = (1f - u) * Mathf.Clamp01(u / 0.08f), shrink = Mathf.Lerp(1f, 0.14f, u * u);
            Vector3 fwd = fx.FacingWorld, right = Vector3.Cross(Vector3.up, fwd).normalized;
            var origin = fx.OriginWorld + Vector3.up * 1.12f + fwd * 0.22f;
            float zTail = Mathf.Lerp(0.0f, 0.28f, u), zPeak = Mathf.Lerp(0.32f, 0.68f, lunge), zTip = Mathf.Lerp(0.56f, 0.96f, lunge);
            var colOuter = new Color(0.84f, 0.16f, 0.12f, 0.32f * fade);
            var colCore = new Color(0.94f, 0.68f, 0.54f, 0.40f * fade);
            var colEdge = new Color(0.76f, 0.12f, 0.08f, 0f);
            EmitStabFin(origin, fwd, right, zTail, zPeak, zTip, 0.11f * shrink, colOuter, colEdge, ref bMin, ref bMax);
            EmitStabFin(origin, fwd, Vector3.up, zTail, zPeak, zTip, 0.095f * shrink, colOuter, colEdge, ref bMin, ref bMax);
            EmitStabFin(origin, fwd, right, zTail + 0.04f, zPeak, zTip, 0.040f * shrink, colCore, colOuter, ref bMin, ref bMax);
            EmitStabFin(origin, fwd, Vector3.up, zTail + 0.04f, zPeak, zTip, 0.040f * shrink, colCore, colOuter, ref bMin, ref bMax);

            const int arcSegs = 10;
            float rOuter = Mathf.Lerp(0.24f, 0.44f, u), rInner = rOuter * Mathf.Lerp(0.68f, 0.92f, u);
            var arcCenter = origin + fwd * Mathf.Lerp(0.28f, 0.56f, lunge);
            int baseVert = b3pSlashVerts.Count;
            for (int k = 0; k <= arcSegs; k++)
            {
                float frac = (float)k / arcSegs, ang = Mathf.Lerp(-38f, 38f, frac) * Mathf.Deg2Rad;
                var dir = fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang);
                AddBilly3pVert(arcCenter + dir * rInner, new Color(0.84f, 0.18f, 0.12f, 0f), ref bMin, ref bMax);
                AddBilly3pVert(arcCenter + dir * rOuter, new Color(0.92f, 0.56f, 0.36f, 0.34f * Mathf.Max(0f, Mathf.Sin(frac * Mathf.PI)) * fade), ref bMin, ref bMax);
                if (k > 0) AddBilly3pQuad(baseVert + (k - 1) * 2, baseVert + k * 2, baseVert + k * 2 + 1, baseVert + (k - 1) * 2 + 1);
            }
        }

        static void EmitStabFin(
            Vector3 origin, Vector3 fwd, Vector3 side, float zTail, float zPeak, float zTip, float halfW,
            Color centerCol, Color edgeCol, ref Vector3 bMin, ref Vector3 bMax)
        {
            Vector3 pMid = origin + fwd * zPeak;
            int b = b3pSlashVerts.Count;
            AddBilly3pVert(origin + fwd * zTail, edgeCol, ref bMin, ref bMax);
            AddBilly3pVert(pMid, centerCol, ref bMin, ref bMax);
            AddBilly3pVert(origin + fwd * zTip, centerCol, ref bMin, ref bMax);
            AddBilly3pVert(pMid - side * halfW, edgeCol, ref bMin, ref bMax);
            AddBilly3pVert(pMid + side * halfW, edgeCol, ref bMin, ref bMax);
            AddBilly3pQuad(b + 1, b, b + 3, b + 2);
            AddBilly3pQuad(b + 1, b + 2, b + 4, b);
        }

        void ClearBilly3pSlashFx()
        {
            billy3pSlashes.Clear();
            if (billy3pSlashMesh != null) billy3pSlashMesh.Clear(false);
            if (billy3pSlashRoot != null && billy3pSlashRoot.activeSelf) billy3pSlashRoot.SetActive(false);
            if (isActiveAndEnabled) return;
            ViewRuntimeUtils.DestroySafe(ref billy3pSlashMesh);
            ViewRuntimeUtils.DestroySafe(ref billy3pSlashRoot);
            billy3pSlashMr = null;
        }
    }
}
