using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int HeiCableSides = 6;
        const int HeiCableSegs = 20;
        const int HeiLatchSparkCount = 3;
        const int HeiWindStreakCount = 4;
        const float HeiWireRetractDuration = 0.14f;

        static Material heiSteelCableMat;
        static Material heiHookSteelMat;
        static Texture2D heiCableBraidTex;

        sealed class HeiSteelCableRig
        {
            public GameObject Root;
            public Mesh TubeMesh;
            public MeshFilter TubeFilter;
            public MeshRenderer TubeRenderer;
            public Vector3[] Spine;
            public Vector3[] Verts;
            public Vector3[] Normals;
            public GameObject HookTip;
            public MeshFilter HookFilter;
            public MeshRenderer HookRenderer;
            public LineRenderer ImpactRing;
            public LineRenderer[] LatchSparks;
            public Vector3[] LatchSparkDirs;
            public float TwangAge;
            public bool HadLatched;
            public bool Retracting;
            public float RetractAge;
            public Vector3 LastAnchorWorld;
            public Vector3 RetractAnchorWorld;
        }

        sealed class HeiWindStreakRig
        {
            public GameObject Root;
            public LineRenderer[] Streaks;
            public float Phase;
        }

        static Texture2D GetHeiCableBraidTexture()
        {
            if (heiCableBraidTex != null) return heiCableBraidTex;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "HeiSteelCableBraidTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float v = (float)y / size;
                    // Sleek dark charcoal-gunmetal piano-wire sheen matching Darker than Black.
                    float strandA = Mathf.Sin((u * 4f + v * 6f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float strandB = Mathf.Sin((u * 4f - v * 6f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float ridge = Mathf.Pow(Mathf.Max(strandA, strandB * 0.6f), 1.6f);
                    float lum = Mathf.Lerp(0.18f, 0.62f, ridge);
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(175f * lum), 24, 152);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(182f * lum), 26, 158);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(196f * lum), 30, 170);
                    px[y * size + x] = new Color32(r, g, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            heiCableBraidTex = tex;
            return heiCableBraidTex;
        }

        static Material GetHeiSteelCableMaterial()
        {
            if (heiSteelCableMat != null) return heiSteelCableMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            heiSteelCableMat = new Material(sh) { name = "HeiSteelCableMat", hideFlags = HideFlags.DontSave };
            if (heiSteelCableMat.HasProperty("_BaseMap")) heiSteelCableMat.SetTexture("_BaseMap", GetHeiCableBraidTexture());
            if (heiSteelCableMat.HasProperty("_BaseColor")) heiSteelCableMat.SetColor("_BaseColor", new Color(0.20f, 0.22f, 0.26f, 1f));
            if (heiSteelCableMat.HasProperty("_Metallic")) heiSteelCableMat.SetFloat("_Metallic", 0.78f);
            if (heiSteelCableMat.HasProperty("_Smoothness")) heiSteelCableMat.SetFloat("_Smoothness", 0.56f);
            if (heiSteelCableMat.HasProperty("_EmissionColor"))
            {
                heiSteelCableMat.EnableKeyword("_EMISSION");
                heiSteelCableMat.SetColor("_EmissionColor", new Color(0.05f, 0.06f, 0.08f, 1f));
            }
            return heiSteelCableMat;
        }

        static Material GetHeiHookSteelMaterial(Material sourceMat)
        {
            if (heiHookSteelMat != null) return heiHookSteelMat;
            if (sourceMat != null)
            {
                heiHookSteelMat = new Material(sourceMat) { name = "HeiGrappleHookMat", hideFlags = HideFlags.DontSave };
                if (heiHookSteelMat.HasProperty("_Metallic")) heiHookSteelMat.SetFloat("_Metallic", 0.85f);
                if (heiHookSteelMat.HasProperty("_Smoothness")) heiHookSteelMat.SetFloat("_Smoothness", 0.72f);
                if (heiHookSteelMat.HasProperty("_EmissionColor"))
                {
                    heiHookSteelMat.EnableKeyword("_EMISSION");
                    heiHookSteelMat.SetColor("_EmissionColor", new Color(0.14f, 0.16f, 0.20f, 1f));
                }
                return heiHookSteelMat;
            }
            return GetHeiSteelCableMaterial();
        }

        static void DisposeSharedHeiCableAssets()
        {
            DestroyRuntimeObj(ref heiSteelCableMat);
            DestroyRuntimeObj(ref heiHookSteelMat);
            DestroyRuntimeObj(ref heiCableBraidTex);
        }

        HeiSteelCableRig CreateHeiSteelCableRig(HeiLoadoutView hv)
        {
            var root = new GameObject("HeiSteelCable");
            root.transform.SetParent(transform, false);

            int ringVerts = HeiCableSides + 1;
            int rows = HeiCableSegs + 1;
            int vertCount = rows * ringVerts;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[HeiCableSegs * HeiCableSides * 6];

            for (int row = 0; row < rows; row++)
            {
                float v = (float)row / HeiCableSegs;
                for (int s = 0; s < ringVerts; s++)
                {
                    uvs[row * ringVerts + s] = new Vector2((float)s / HeiCableSides, v * 36f);
                    norms[row * ringVerts + s] = Vector3.up;
                }
            }

            int ti = 0;
            for (int row = 0; row < HeiCableSegs; row++)
            {
                int r0 = row * ringVerts;
                int r1 = (row + 1) * ringVerts;
                for (int s = 0; s < HeiCableSides; s++)
                {
                    int a = r0 + s;
                    int b = r0 + s + 1;
                    int c = r1 + s;
                    int d = r1 + s + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "HeiSteelCableTube", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 80f);

            var tubeGo = new GameObject("SteelTube");
            tubeGo.transform.SetParent(root.transform, false);
            var mf = tubeGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = tubeGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetHeiSteelCableMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Embed Hei's own steel dagger mesh ("Geoset_1") at the tip of the wire as the grappling spike-hook.
            var hookGo = new GameObject("SteelHookDagger");
            hookGo.transform.SetParent(root.transform, false);
            var hookMf = hookGo.AddComponent<MeshFilter>();
            var hookMr = hookGo.AddComponent<MeshRenderer>();
            if (hv.BakedDaggerMesh != null)
            {
                hookMf.sharedMesh = hv.BakedDaggerMesh;
                hookMr.sharedMaterial = GetHeiHookSteelMaterial(hv.DaggerRenderer != null ? hv.DaggerRenderer.sharedMaterial : null);
                hookGo.transform.localScale = Vector3.one * 0.88f;
            }
            hookMr.shadowCastingMode = ShadowCastingMode.Off;
            hookMr.receiveShadows = false;

            // Dry neutral steel impact ring + 3 crisp silver-white metallic glint sparks when dagger-hook bites into masonry/steel.
            var impactRing = CreateHeiArcLine(root.transform, "HookImpactRing", 19, 0.013f, 0.013f, additive: true);
            impactRing.loop = true;

            var sparks = new LineRenderer[HeiLatchSparkCount];
            var sparkDirs = new Vector3[HeiLatchSparkCount];
            for (int i = 0; i < HeiLatchSparkCount; i++)
            {
                sparks[i] = CreateHeiArcLine(root.transform, $"MetalGlint_{i}", 2, 0.018f, 0.003f, additive: true);
                sparks[i].enabled = false;
                float a = (i / (float)HeiLatchSparkCount) * Mathf.PI * 2f + 0.45f;
                sparkDirs[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.85f + 0.25f, 0.4f).normalized;
            }

            root.SetActive(false);
            return new HeiSteelCableRig
            {
                Root = root,
                TubeMesh = mesh,
                TubeFilter = mf,
                TubeRenderer = mr,
                Spine = new Vector3[rows],
                Verts = verts,
                Normals = norms,
                HookTip = hookGo,
                HookFilter = hookMf,
                HookRenderer = hookMr,
                ImpactRing = impactRing,
                LatchSparks = sparks,
                LatchSparkDirs = sparkDirs,
                TwangAge = 99f,
            };
        }

        HeiWindStreakRig CreateHeiWindStreakRig()
        {
            var root = new GameObject("HeiWindStreaks");
            root.transform.SetParent(transform, false);
            var streaks = new LineRenderer[HeiWindStreakCount];
            for (int i = 0; i < HeiWindStreakCount; i++)
            {
                var lr = CreateHeiArcLine(root.transform, $"WindStreak_{i}", 5, 0.022f, 0.002f, additive: true);
                lr.enabled = false;
                streaks[i] = lr;
            }
            root.SetActive(false);
            return new HeiWindStreakRig { Root = root, Streaks = streaks };
        }

        void UpdateHeiWindStreaks(HeiLoadoutView hv, Entry e, Fbt.Core.HeiW w, bool show, float unitTimeScale)
        {
            if (!show || w == null || e?.Transform == null)
            {
                if (hv.WindRig != null && hv.WindRig.Root != null && hv.WindRig.Root.activeSelf)
                    hv.WindRig.Root.SetActive(false);
                return;
            }

            Vector3 vel3 = new Vector3(w.VelXY.X, w.VelZ, w.VelXY.Y);
            float spd = vel3.magnitude;
            float alphaFactor = Mathf.Clamp01((spd - 1020f) / 720f);
            if (alphaFactor <= 0.02f)
            {
                if (hv.WindRig != null && hv.WindRig.Root != null && hv.WindRig.Root.activeSelf)
                    hv.WindRig.Root.SetActive(false);
                return;
            }

            if (hv.WindRig == null) hv.WindRig = CreateHeiWindStreakRig();
            var rig = hv.WindRig;
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            if (!wasWorldPaused)
                rig.Phase += frameDt * Mathf.Max(0.05f, unitTimeScale) * 5.2f;

            Vector3 fwd = vel3 / spd;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();
            Vector3 up = Vector3.Cross(fwd, right).normalized;

            Vector3 center = e.Transform.position + Vector3.up * 0.95f;
            float baseLen = Mathf.Lerp(1.35f, 2.75f, alphaFactor);

            for (int i = 0; i < rig.Streaks.Length; i++)
            {
                var lr = rig.Streaks[i];
                if (lr == null) continue;
                lr.enabled = true;

                float cycle = Mathf.Repeat(rig.Phase + i * 0.27f, 1f);
                float env = Mathf.Sin(cycle * Mathf.PI);
                float ang = i * (Mathf.PI * 0.5f) + 0.55f + Mathf.Floor(rig.Phase + i * 0.27f) * 1.13f;
                float radial = 0.42f + (i % 2) * 0.22f;
                Vector3 offset = (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * radial;
                Vector3 head = center + offset + fwd * (0.45f - cycle * 1.15f);
                float len = baseLen * (0.65f + 0.35f * env);

                int n = lr.positionCount;
                for (int p = 0; p < n; p++)
                {
                    float f = (float)p / (n - 1);
                    lr.SetPosition(p, head - fwd * (len * f));
                }

                float a = alphaFactor * env * 0.30f;
                lr.startColor = new Color(0.92f, 0.95f, 1.00f, a);
                lr.endColor = new Color(0.84f, 0.88f, 0.96f, 0f);
            }
        }

        void UpdateHeiSteelCable(HeiLoadoutView hv, Fbt.Core.HeiW w, Vector3 handPos, Vector3 anchorWorld, float unitTimeScale, bool retractingOnly)
        {
            if (hv.CableRig == null) hv.CableRig = CreateHeiSteelCableRig(hv);
            var rig = hv.CableRig;

            if (retractingOnly)
            {
                if (!rig.Retracting)
                {
                    if (rig.Root.activeSelf) rig.Root.SetActive(false);
                    return;
                }
                if (!wasWorldPaused)
                    rig.RetractAge += frameDt * Mathf.Max(0.05f, unitTimeScale);
                if (rig.RetractAge >= HeiWireRetractDuration)
                {
                    rig.Retracting = false;
                    rig.HadLatched = false;
                    if (rig.Root.activeSelf) rig.Root.SetActive(false);
                    return;
                }
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);
                float u = Mathf.Clamp01(rig.RetractAge / HeiWireRetractDuration);
                float ease = u * u;
                Vector3 retractTip = Vector3.Lerp(rig.RetractAnchorWorld, handPos, ease);
                BuildHeiCableGeometry(rig, handPos, retractTip, rig.RetractAnchorWorld,
                    latched: false, tension: 0.25f, whipAmp: 0.16f * (1f - u), whipPhase: rig.RetractAge * 75f,
                    twangAmp: 0f, invertHook: true, showImpact: false);
                return;
            }

            rig.Retracting = false;
            rig.LastAnchorWorld = anchorWorld;
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);

            bool latched = w.State == Fbt.Core.HeiGrappleState.Pulling;
            if (latched && !rig.HadLatched)
                rig.TwangAge = 0f;
            rig.HadLatched = latched;
            if (!wasWorldPaused)
                rig.TwangAge += frameDt * Mathf.Max(0.05f, unitTimeScale);

            float shootFrac = 1f;
            if (w.State == Fbt.Core.HeiGrappleState.Shooting)
            {
                float shootDur = w.ActiveShootDuration > 0.01f ? w.ActiveShootDuration : w.ShootDuration;
                float raw = Mathf.Clamp01(w.PhaseTime / Mathf.Max(0.01f, shootDur));
                shootFrac = 1f - (1f - raw) * (1f - raw);
            }
            Vector3 tipPos = Vector3.Lerp(handPos, anchorWorld, shootFrac);
            float tension = latched ? Mathf.Clamp01(w.WireTension) : 0.35f;
            float shootWhip = w.State == Fbt.Core.HeiGrappleState.Shooting ? 0.09f * (1f - shootFrac) : 0f;
            float twangAmp = latched && rig.TwangAge < 0.18f
                ? 0.042f * Mathf.Exp(-18f * rig.TwangAge) * Mathf.Sin(110f * rig.TwangAge)
                : 0f;
            bool showImpact = latched && rig.TwangAge < 0.13f;

            BuildHeiCableGeometry(rig, handPos, tipPos, anchorWorld,
                latched, tension, shootWhip, -w.PhaseTime * 68f, twangAmp, invertHook: false, showImpact);
        }

        static void BuildHeiCableGeometry(
            HeiSteelCableRig rig,
            Vector3 handPos,
            Vector3 tipPos,
            Vector3 anchorWorld,
            bool latched,
            float tension,
            float whipAmp,
            float whipPhase,
            float twangAmp,
            bool invertHook,
            bool showImpact)
        {
            Vector3 seg = tipPos - handPos;
            float segLen = seg.magnitude;
            Vector3 dir = segLen > 1e-4f ? seg / segLen : Vector3.forward;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
            else perpA.Normalize();
            Vector3 perpB = Vector3.Cross(dir, perpA).normalized;

            float catenarySag = (1f - tension) * Mathf.Min(0.65f, segLen * 0.08f);

            var spine = rig.Spine;
            int rows = spine.Length;
            for (int i = 0; i < rows; i++)
            {
                float f = (float)i / (rows - 1);
                float arch = 4f * f * (1f - f);
                float sPi = Mathf.Sin(f * Mathf.PI);
                float whip = Mathf.Sin(f * Mathf.PI * 3f + whipPhase) * whipAmp * sPi;
                float twang = twangAmp * sPi;
                Vector3 pt = Vector3.Lerp(handPos, tipPos, f);
                pt += perpA * (whip + twang) - Vector3.up * (catenarySag * arch) + perpB * (twang * 0.30f);
                spine[i] = pt;
            }

            // Sleek razor-thin 3D matte charcoal steel wire (~2.2 cm near hand, ~1.7 cm at hook).
            var verts = rig.Verts;
            var norms = rig.Normals;
            int ringVerts = HeiCableSides + 1;
            const float handRadius = 0.011f;
            const float tipRadius = 0.0085f;

            Vector3 boundsMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 boundsMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            for (int row = 0; row < rows; row++)
            {
                float f = (float)row / (rows - 1);
                float radius = Mathf.Lerp(handRadius, tipRadius, f);
                Vector3 tan;
                if (row == 0) tan = spine[1] - spine[0];
                else if (row == rows - 1) tan = spine[row] - spine[row - 1];
                else tan = spine[row + 1] - spine[row - 1];
                if (tan.sqrMagnitude < 1e-6f) tan = dir;
                else tan.Normalize();

                Vector3 nA = Vector3.Cross(tan, Vector3.up);
                if (nA.sqrMagnitude < 1e-4f) nA = perpA;
                else nA.Normalize();
                Vector3 nB = Vector3.Cross(tan, nA).normalized;

                Vector3 center = spine[row];
                int baseIdx = row * ringVerts;
                for (int s = 0; s < ringVerts; s++)
                {
                    float ang = (float)s / HeiCableSides * Mathf.PI * 2f;
                    Vector3 n = nA * Mathf.Cos(ang) + nB * Mathf.Sin(ang);
                    Vector3 v = center + n * radius;
                    verts[baseIdx + s] = v;
                    norms[baseIdx + s] = n;
                    boundsMin = Vector3.Min(boundsMin, v);
                    boundsMax = Vector3.Max(boundsMax, v);
                }
            }

            rig.TubeMesh.vertices = verts;
            rig.TubeMesh.normals = norms;
            rig.TubeMesh.bounds = new Bounds((boundsMin + boundsMax) * 0.5f, (boundsMax - boundsMin) + Vector3.one * 0.25f);

            // Position & aim the steel dagger-hook right at the tip of the wire.
            if (rig.HookTip != null)
            {
                bool hasMesh = rig.HookFilter != null && rig.HookFilter.sharedMesh != null && segLen > 0.12f;
                if (rig.HookTip.activeSelf != hasMesh) rig.HookTip.SetActive(hasMesh);
                if (hasMesh)
                {
                    Vector3 hookDir = invertHook ? -dir : dir;
                    Vector3 hookPos = latched ? tipPos - dir * 0.16f : tipPos - dir * 0.08f;
                    var rot = Quaternion.LookRotation(hookDir, Vector3.up);
                    rig.HookTip.transform.SetPositionAndRotation(hookPos, rot);
                }
            }

            // Dry neutral steel impact ring + crisp metallic glint sparks over 0.13s when dagger bites into masonry/steel.
            if (rig.ImpactRing != null)
            {
                rig.ImpactRing.enabled = showImpact;
                if (showImpact)
                {
                    float u = rig.TwangAge / 0.13f;
                    float rad = Mathf.Lerp(0.06f, 0.24f, 1f - (1f - u) * (1f - u));
                    float alpha = (1f - u) * 0.65f;
                    var col = new Color(0.95f, 0.96f, 0.98f, alpha);
                    rig.ImpactRing.startColor = col;
                    rig.ImpactRing.endColor = col;
                    SetRingPoints(rig.ImpactRing, anchorWorld - dir * 0.04f, -dir, rad);
                }
            }

            if (rig.LatchSparks != null)
            {
                for (int i = 0; i < rig.LatchSparks.Length; i++)
                {
                    var sp = rig.LatchSparks[i];
                    if (sp == null) continue;
                    sp.enabled = showImpact;
                    if (!showImpact) continue;

                    float u = rig.TwangAge / 0.13f;
                    Vector3 dLocal = rig.LatchSparkDirs[i];
                    Vector3 sDir = (perpA * dLocal.x + perpB * dLocal.y - dir * dLocal.z).normalized;
                    float reach = Mathf.Lerp(0.04f, 0.34f, 1f - (1f - u) * (1f - u));
                    Vector3 origin = anchorWorld - dir * 0.04f;
                    sp.SetPosition(0, origin + sDir * (reach * 0.30f));
                    sp.SetPosition(1, origin + sDir * reach);
                    float a = (1f - u) * 0.85f;
                    sp.startColor = new Color(1.0f, 0.98f, 0.94f, a);
                    sp.endColor = new Color(0.86f, 0.88f, 0.92f, 0f);
                }
            }
        }
    }
}
