using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int HeiCableSides = 8;
        const int HeiCableSegs = 20;
        const int HeiWindStreakCount = 4;
        const float HeiWireRetractDuration = 0.14f;
        const float HeiWirePulseDuration = 0.26f;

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
            public ElectricQuadSlot SurgeA;
            public ElectricQuadSlot SurgeB;
            public ElectricQuadSlot BiteSpark;
            public ElectricQuadSlot BiteCorona;
            public float TwangAge;
            public float PulseAge;
            public float Phase;
            public bool HadBittenOrLatched;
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
                    // High-contrast dark gunmetal-obsidian braid with crisp silver-chrome wire ridges.
                    float strandA = Mathf.Sin((u * 4f + v * 6f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float strandB = Mathf.Sin((u * 4f - v * 6f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float ridge = Mathf.Pow(Mathf.Max(strandA, strandB * 0.72f), 2.1f);
                    float lum = Mathf.Lerp(0.11f, 0.94f, ridge);
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(204f * lum), 20, 206);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(218f * lum), 24, 220);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(238f * lum), 32, 240);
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
            if (heiSteelCableMat.HasProperty("_BaseColor")) heiSteelCableMat.SetColor("_BaseColor", new Color(0.16f, 0.19f, 0.24f, 1f));
            if (heiSteelCableMat.HasProperty("_Metallic")) heiSteelCableMat.SetFloat("_Metallic", 0.42f);
            if (heiSteelCableMat.HasProperty("_Smoothness")) heiSteelCableMat.SetFloat("_Smoothness", 0.62f);
            if (heiSteelCableMat.HasProperty("_EmissionColor"))
            {
                heiSteelCableMat.EnableKeyword("_EMISSION");
                heiSteelCableMat.SetColor("_EmissionColor", new Color(0.025f, 0.040f, 0.065f, 1f));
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
                    heiHookSteelMat.SetColor("_EmissionColor", new Color(0.24f, 0.27f, 0.34f, 1f));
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

        static Mesh CreateHeiSteelTubeMesh(string name, int segs, out Vector3[] verts, out Vector3[] norms)
        {
            int ringVerts = HeiCableSides + 1;
            int rows = segs + 1;
            int vertCount = rows * ringVerts;
            verts = new Vector3[vertCount];
            norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segs * HeiCableSides * 6];

            for (int row = 0; row < rows; row++)
            {
                float v = (float)row / segs;
                for (int s = 0; s < ringVerts; s++)
                {
                    uvs[row * ringVerts + s] = new Vector2((float)s / HeiCableSides, v * 36f);
                    norms[row * ringVerts + s] = Vector3.up;
                }
            }

            int ti = 0;
            for (int row = 0; row < segs; row++)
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

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 80f);
            return mesh;
        }

        static void FillHeiSteelTubeMesh(
            Mesh tubeMesh,
            Vector3[] spine,
            Vector3[] verts,
            Vector3[] norms,
            Vector3 fallbackDir,
            Vector3 fallbackPerpA,
            float startRadius,
            float endRadius)
        {
            int rows = spine.Length;
            int ringVerts = HeiCableSides + 1;
            Vector3 boundsMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 boundsMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            for (int row = 0; row < rows; row++)
            {
                float f = (float)row / (rows - 1);
                float radius = Mathf.Lerp(startRadius, endRadius, f);
                Vector3 tan;
                if (row == 0) tan = spine[1] - spine[0];
                else if (row == rows - 1) tan = spine[row] - spine[row - 1];
                else tan = spine[row + 1] - spine[row - 1];
                if (tan.sqrMagnitude < 1e-6f) tan = fallbackDir;
                else tan.Normalize();

                Vector3 nA = Vector3.Cross(tan, Vector3.up);
                if (nA.sqrMagnitude < 1e-4f) nA = fallbackPerpA;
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

            tubeMesh.vertices = verts;
            tubeMesh.normals = norms;
            tubeMesh.bounds = new Bounds((boundsMin + boundsMax) * 0.5f, (boundsMax - boundsMin) + Vector3.one * 0.25f);
        }

        HeiSteelCableRig CreateHeiSteelCableRig(HeiLoadoutView hv)
        {
            EnsureHeiComboElectricAssets();
            var root = new GameObject("HeiSteelCable");
            root.transform.SetParent(transform, false);

            var mesh = CreateHeiSteelTubeMesh("HeiSteelCableTube", HeiCableSegs, out var verts, out var norms);
            int rows = HeiCableSegs + 1;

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
                hookGo.transform.localScale = Vector3.one * 1.15f;
            }
            hookMr.shadowCastingMode = ShadowCastingMode.Off;
            hookMr.receiveShadows = false;

            var surgeA = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "WireSurgeA", heiElectricBoltMat) : null;
            var surgeB = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "WireSurgeB", heiElectricBoltMat) : null;
            var biteSpark = heiElectricSparkMat != null ? CreateElectricQuadSlot(root.transform, "WireBiteSpark", heiElectricSparkMat) : null;
            var biteCorona = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, "WireBiteCorona", heiElectricCoronaMat) : null;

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
                SurgeA = surgeA,
                SurgeB = surgeB,
                BiteSpark = biteSpark,
                BiteCorona = biteCorona,
                TwangAge = 99f,
                PulseAge = 99f,
            };
        }

        static void HideHeiSteelCableElectricSlots(HeiSteelCableRig rig)
        {
            if (rig == null) return;
            if (rig.SurgeA?.Renderer != null) rig.SurgeA.Renderer.enabled = false;
            if (rig.SurgeB?.Renderer != null) rig.SurgeB.Renderer.enabled = false;
            if (rig.BiteSpark?.Renderer != null) rig.BiteSpark.Renderer.enabled = false;
            if (rig.BiteCorona?.Renderer != null) rig.BiteCorona.Renderer.enabled = false;
        }

        static void HideHeiSteelCableRig(HeiSteelCableRig rig)
        {
            if (rig == null) return;
            rig.Retracting = false;
            rig.HadBittenOrLatched = false;
            HideHeiSteelCableElectricSlots(rig);
            if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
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
                    HideHeiSteelCableRig(rig);
                    return;
                }
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);
                HideHeiSteelCableElectricSlots(rig);
                float u = Mathf.Clamp01(rig.RetractAge / HeiWireRetractDuration);
                float ease = u * u;
                Vector3 retractTip = Vector3.Lerp(rig.RetractAnchorWorld, handPos, ease);
                BuildHeiCableGeometry(rig, handPos, retractTip,
                    latched: false, tension: 0.25f, whipAmp: 0.16f * (1f - u), whipPhase: rig.RetractAge * 75f,
                    twangAmp: 0f, invertHook: true);
                return;
            }

            rig.Retracting = false;
            rig.LastAnchorWorld = anchorWorld;
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);

            bool shooting = w.State == Fbt.Core.HeiGrappleState.Shooting && !w.IsWireBiting;
            bool biting = w.IsWireBiting;
            bool latched = w.State == Fbt.Core.HeiGrappleState.Pulling;
            bool embedded = biting || latched;
            bool towing = w.TowTargetId >= 0;
            if (embedded && !rig.HadBittenOrLatched)
            {
                rig.TwangAge = 0f;
                rig.PulseAge = 0f;
            }
            if (hv.PendingWirePulse)
            {
                hv.PendingWirePulse = false;
                rig.PulseAge = 0f;
            }
            rig.HadBittenOrLatched = embedded;
            float cableDt = wasWorldPaused ? 0f : frameDt * Mathf.Max(0.05f, unitTimeScale);
            rig.TwangAge += cableDt;
            rig.PulseAge += cableDt;
            rig.Phase += cableDt;

            float shootFrac = 1f;
            if (shooting)
            {
                float travelDur = w.ActiveWireTravelDuration > 0.01f ? w.ActiveWireTravelDuration : w.ShootDuration;
                float raw = Mathf.Clamp01(w.PhaseTime / Mathf.Max(0.01f, travelDur));
                shootFrac = 1f - (1f - raw) * (1f - raw);
            }
            Vector3 tipPos = Vector3.Lerp(handPos, anchorWorld, shootFrac);
            float tension = embedded ? Mathf.Clamp01(w.WireTension) : 0.28f;
            float shootWhip = shooting ? 0.11f * (1f - shootFrac) : 0f;
            float twangAmp = embedded && rig.TwangAge < 0.20f
                ? 0.048f * Mathf.Exp(-16f * rig.TwangAge) * Mathf.Sin(115f * rig.TwangAge)
                : 0f;

            BuildHeiCableGeometry(rig, handPos, tipPos,
                embedded, tension, shootWhip, -w.PhaseTime * 68f, twangAmp, invertHook: false);
            UpdateHeiWireElectricFx(rig, tipPos - handPos, anchorWorld, shooting, embedded, towing, Camera.main);
        }

        static void UpdateHeiWireElectricFx(HeiSteelCableRig rig, Vector3 seg, Vector3 anchorWorld,
            bool shooting, bool embedded, bool towing, Camera cam)
        {
            if (rig.Spine == null || rig.Spine.Length < 2 || seg.sqrMagnitude < 0.09f)
            {
                HideHeiSteelCableElectricSlots(rig);
                return;
            }

            Vector3 camPos = cam != null ? cam.transform.position : anchorWorld + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            bool pulsing = rig.PulseAge < HeiWirePulseDuration;

            if (rig.SurgeA != null && rig.SurgeB != null)
            {
                if (pulsing)
                {
                    float u = Mathf.Clamp01(rig.PulseAge / HeiWirePulseDuration);
                    float head = Mathf.Clamp01(u * 1.50f);
                    float tail = Mathf.Clamp01(head - 0.56f);
                    float mid = (tail + head) * 0.5f;
                    float fade = (1f - u * u) * 2.15f;
                    int step = Mathf.FloorToInt(u * 9f);
                    PlaceElectricRibbon(rig.SurgeA, SampleSpine(rig.Spine, tail), SampleSpine(rig.Spine, mid),
                        Mathf.Lerp(0.68f, 0.36f, u), camPos, pullTowardCam: 0.12f, lengthPad: 1.22f);
                    ApplyElectricBlock(rig.SurgeA, 2f, 4f, (step * 3) & 7, (step & 1) != 0, fade, HeiElecBoltOuter, HeiElecBoltCore);
                    PlaceElectricRibbon(rig.SurgeB, SampleSpine(rig.Spine, mid), SampleSpine(rig.Spine, head),
                        Mathf.Lerp(0.76f, 0.40f, u), camPos, pullTowardCam: 0.13f, lengthPad: 1.22f);
                    ApplyElectricBlock(rig.SurgeB, 2f, 4f, (step * 5 + 3) & 7, (step & 1) == 0, fade * 1.1f, HeiElecBoltOuter, HeiElecBoltCore);
                }
                else if (shooting || towing)
                {
                    int tick = Mathf.FloorToInt(rig.Phase * 30f);
                    float strength = towing ? 1.55f : 1.45f;
                    PlaceElectricRibbon(rig.SurgeA, SampleSpine(rig.Spine, 0.05f), SampleSpine(rig.Spine, 0.56f),
                        0.48f, camPos, pullTowardCam: 0.11f, lengthPad: 1.18f);
                    ApplyElectricBlock(rig.SurgeA, 2f, 4f, (tick * 3 + 1) & 7, (tick & 1) != 0, strength, HeiElecArcOuter, HeiElecArcCore);
                    PlaceElectricRibbon(rig.SurgeB, SampleSpine(rig.Spine, 0.46f), SampleSpine(rig.Spine, 0.98f),
                        0.52f, camPos, pullTowardCam: 0.12f, lengthPad: 1.18f);
                    ApplyElectricBlock(rig.SurgeB, 2f, 4f, (tick * 5 + 4) & 7, (tick & 1) == 0, strength * 1.08f, HeiElecArcOuter, HeiElecArcCore);
                }
                else if (embedded)
                {
                    float cycle = Mathf.Repeat(rig.Phase * 1.65f, 1f);
                    if (cycle < 0.54f)
                    {
                        float cu = cycle / 0.54f;
                        float s1 = Mathf.Clamp01(cu * 1.25f);
                        float s0 = Mathf.Clamp01(s1 - 0.36f);
                        int f = Mathf.FloorToInt(cu * 6f) & 7;
                        PlaceElectricRibbon(rig.SurgeA, SampleSpine(rig.Spine, s0), SampleSpine(rig.Spine, s1),
                            0.42f, camPos, pullTowardCam: 0.11f, lengthPad: 1.18f);
                        ApplyElectricBlock(rig.SurgeA, 2f, 4f, f, (f & 1) != 0, Mathf.Sin(cu * Mathf.PI) * 1.35f, HeiElecArcOuter, HeiElecArcCore);
                    }
                    else rig.SurgeA.Renderer.enabled = false;
                    rig.SurgeB.Renderer.enabled = false;
                }
                else
                {
                    rig.SurgeA.Renderer.enabled = false;
                    rig.SurgeB.Renderer.enabled = false;
                }
            }

            // Crisp metallic-electric starburst + brief corona right where the steel dagger-hook bites into wall/roof/lamp.
            bool showBite = embedded && rig.TwangAge < 0.18f;
            if (rig.BiteSpark != null)
            {
                if (showBite)
                {
                    float bu = Mathf.Clamp01(rig.TwangAge / 0.18f);
                    float fade = 1f - bu * bu;
                    int step = Mathf.FloorToInt(bu * 4f);
                    PlaceElectricCard(rig.BiteSpark, anchorWorld, Mathf.Lerp(0.62f, 1.05f, bu), camPos, camRot, (step * 79 + 19) % 360, pullTowardCam: 0.15f);
                    ApplyElectricBlock(rig.BiteSpark, 2f, 2f, step & 3, false, fade * 1.95f, HeiQSteelRicochetOuter, HeiQSteelRicochetCore);
                }
                else rig.BiteSpark.Renderer.enabled = false;
            }
            if (rig.BiteCorona != null)
            {
                if (showBite || (embedded && towing && EvalElectricBurst(rig.Phase, 0.40f, 0.2f, 0.58f, 16, 41, out _, out _, out _, out _)))
                {
                    int step = Mathf.FloorToInt(rig.Phase * 26f);
                    float cFade = showBite ? (1f - Mathf.Clamp01(rig.TwangAge / 0.18f)) * 1.45f : 1.05f;
                    PlaceElectricCard(rig.BiteCorona, anchorWorld, showBite ? 0.92f : 0.72f, camPos, camRot, (step * 97) % 360, pullTowardCam: 0.16f);
                    ApplyElectricBlock(rig.BiteCorona, 4f, 4f, (step * 3) & 15, (step & 1) != 0, cFade, HeiElecCoronaOuter, HeiElecCoronaCore);
                }
                else rig.BiteCorona.Renderer.enabled = false;
            }
        }

        static void BuildHeiCableGeometry(
            HeiSteelCableRig rig,
            Vector3 handPos,
            Vector3 tipPos,
            bool latched,
            float tension,
            float whipAmp,
            float whipPhase,
            float twangAmp,
            bool invertHook)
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

            // Clearly readable 3D dark braided steel cable (~5.8 cm near hand, ~4.2 cm at hook) from gameplay camera height.
            FillHeiSteelTubeMesh(rig.TubeMesh, spine, rig.Verts, rig.Normals, dir, perpA, 0.029f, 0.021f);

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
        }

        // Enqueued inside Update() BEFORE CommitStatusFxFrame so ground decals render every frame!
        void EnqueueHeiTowSpinDecals(HeiLoadoutView hv, Unit unit, HeiW w)
        {
            if (hv == null || unit == null || w == null || !EnsureHeiComboElectricAssets()) return;
            var drawnWorld = boundClient?.World;
            bool ownHero = boundClient != null && IsLocalOwned(drawnWorld, unit, boundClient.OwnUnitId);
            float outerDiam = SimRadiusToDecalDiameter(HeiW.TowThrowImpactRadius);

            if (w.TowSpinActive && unit.IsAlive && (ownHero || IsPointVisible(w.TowSpinAimPoint)))
            {
                float totalDur = w.TowSpinReelDuration + w.TowSpinDuration;
                float elapsed = w.TowSpinReelElapsed + w.TowSpinElapsed;
                float u = totalDur > 1e-4f ? Mathf.Clamp01(elapsed / totalDur) : 1f;
                Vector3 aimW = WorldScale.ToWorld(w.TowSpinAimPoint);
                float innerDiam = Mathf.Lerp(outerDiam * 0.96f, outerDiam * 0.22f, u);
                float phaseDeg = elapsed * 145f;
                float pulse = 0.90f + 0.10f * Mathf.Sin(elapsed * 28f);

                // Subtle dark backing disc so the bright electric-cyan reticle pops even in bright daylight Fuyuki!
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = aimW,
                    Diameter = outerDiam * 1.02f,
                    Height = 2.80f,
                    YawDeg = 0f,
                    Texture = heiComboGroundGlowTex,
                    Tint = new Color(0.02f, 0.05f, 0.11f, 0.42f + 0.20f * u),
                    Additive = false,
                });
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = aimW,
                    Diameter = Mathf.Lerp(1.85f, 3.15f, u),
                    Height = 2.80f,
                    YawDeg = 0f,
                    Texture = heiComboGroundGlowTex,
                    Tint = new Color(0.20f, 0.86f, 1.38f, (0.34f + 0.36f * u) * pulse),
                    Additive = true,
                });
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = aimW,
                    Diameter = outerDiam,
                    Height = 3.00f,
                    YawDeg = phaseDeg * 0.45f,
                    Texture = heiComboHazardRingTex,
                    Tint = new Color(0.32f, 0.96f, 1.55f, (0.86f + 0.14f * u) * pulse),
                    Additive = true,
                });
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = aimW,
                    Diameter = innerDiam,
                    Height = 3.00f,
                    YawDeg = -phaseDeg * 0.90f,
                    Texture = heiComboHazardRingTex,
                    Tint = new Color(0.70f, 1.00f, 1.65f, Mathf.Lerp(0.55f, 1.00f, u)),
                    Additive = true,
                });
            }

            if (w.ThrownUnitId >= 0 && (ownHero || IsPointVisible(w.ThrownExpectedEnd)))
            {
                Vector3 landW = WorldScale.ToWorld(w.ThrownExpectedEnd);
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = landW,
                    Diameter = outerDiam * 1.02f,
                    Height = 2.80f,
                    YawDeg = 0f,
                    Texture = heiComboGroundGlowTex,
                    Tint = new Color(0.02f, 0.05f, 0.11f, 0.44f),
                    Additive = false,
                });
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = landW,
                    Diameter = outerDiam,
                    Height = 3.00f,
                    YawDeg = heiShadowClock * 58f,
                    Texture = heiComboHazardRingTex,
                    Tint = new Color(0.32f, 0.95f, 1.52f, 0.88f),
                    Additive = true,
                });
            }

            if (drawnWorld != null)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.MapPropId < 0 || !HeiQRecast.IsSpinThrowVariant(p.Variant))
                        continue;
                    float remDist = Mathf.Max(0f, p.Distance - p.Traveled);
                    var destSim = p.Position + p.Direction * remDist;
                    if (!ownHero && !IsPointVisible(destSim)) continue;
                    Vector3 landW = WorldScale.ToWorld(destSim);
                    float frac = p.Distance > 1e-3f ? Mathf.Clamp01(p.Traveled / p.Distance) : 1f;
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = landW,
                        Diameter = outerDiam * 1.02f,
                        Height = 2.80f,
                        YawDeg = 0f,
                        Texture = heiComboGroundGlowTex,
                        Tint = new Color(0.02f, 0.05f, 0.11f, 0.44f),
                        Additive = false,
                    });
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = landW,
                        Diameter = outerDiam,
                        Height = 3.00f,
                        YawDeg = heiShadowClock * 62f,
                        Texture = heiComboHazardRingTex,
                        Tint = new Color(0.32f, 0.96f, 1.52f, 0.88f),
                        Additive = true,
                    });
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = landW,
                        Diameter = Mathf.Lerp(outerDiam * 0.90f, outerDiam * 0.24f, frac),
                        Height = 3.00f,
                        YawDeg = -heiShadowClock * 100f,
                        Texture = heiComboHazardRingTex,
                        Tint = new Color(0.68f, 1.00f, 1.62f, 0.90f),
                        Additive = true,
                    });
                }
            }
        }

        void UpdateHeiTowSpinTrailFx(HeiLoadoutView hv, Entry e, Unit unit, HeiW w)
        {
            if (hv == null || unit == null || w == null || wasWorldPaused) return;
            var drawnWorld = boundClient?.World;
            bool ownHero = boundClient != null && IsLocalOwned(drawnWorld, unit, boundClient.OwnUnitId);
            float dt = frameDt * Mathf.Max(0.05f, unit.TimeScale);

            if (w.TowSpinActive && !w.TowSpinReelActive && unit.IsAlive)
            {
                float u = w.TowSpinDuration > 1e-4f ? Mathf.Clamp01(w.TowSpinElapsed / w.TowSpinDuration) : 1f;
                bool casterVisible = e?.Transform != null && (ownHero || (!e.HiddenByFog && !e.MeshHidden));
                if (!casterVisible) return;

                if (!hv.PlayedMidSpinWhoosh && u >= 0.48f)
                {
                    hv.PlayedMidSpinWhoosh = true;
                    PlayHeiCueSfx(e, hv, unit, hidden: false, default, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_dash_wind", 0.56f);
                }

                Vector3 orbitWorld = default;
                bool hasOrbit = false;
                if (w.TowTargetId >= 0)
                {
                    var victimEntry = FindUnitEntryById(w.TowTargetId);
                    if (victimEntry?.Transform != null)
                    {
                        orbitWorld = victimEntry.Transform.position + Vector3.up * 1.05f;
                        hasOrbit = true;
                    }
                }
                else if (w.TowPropId >= 0)
                {
                    if (mapPropViews != null && mapPropViews.TryGetPropVisual(w.TowPropId, out _, out var propBounds, out _, out _))
                    {
                        orbitWorld = propBounds.center;
                        hasOrbit = true;
                    }
                    else if (drawnWorld?.FindDynamicProp(w.TowPropId) is DynamicMapProp dp)
                    {
                        orbitWorld = WorldScale.ToWorld(dp.Position) + Vector3.up * (dp.CurrentHeight * WorldScale.MetersPerUnit + 0.55f);
                        hasOrbit = true;
                    }
                }

                if (hasOrbit)
                {
                    if (!hv.HasLastSpinOrbitPos)
                    {
                        hv.LastSpinOrbitWorld = orbitWorld;
                        hv.HasLastSpinOrbitPos = true;
                        hv.NextSpinTrailIn = 0.025f;
                    }
                    else
                    {
                        hv.NextSpinTrailIn -= dt;
                        if (hv.NextSpinTrailIn <= 0f)
                        {
                            hv.NextSpinTrailIn = 0.036f;
                            if ((orbitWorld - hv.LastSpinOrbitWorld).sqrMagnitude > 0.06f)
                                SpawnHeiBlinkTrace(hv.LastSpinOrbitWorld, orbitWorld, duration: 0.32f);
                            if (EnsureHeiShadowAssets())
                            {
                                Vector3 tangent = orbitWorld - hv.LastSpinOrbitWorld;
                                Vector3 wispVel = tangent.sqrMagnitude > 1e-4f
                                    ? -tangent.normalized * 1.4f + Vector3.up * 0.6f
                                    : Vector3.up * 0.8f;
                                SpawnHeiShadowWisp(orbitWorld, wispVel, scale: 0.56f, duration: 0.26f, intensity: 0.68f + 0.32f * u);
                            }
                            hv.LastSpinOrbitWorld = orbitWorld;
                        }
                    }
                }
                return;
            }

            // Diagonal meteor trail behind a flung enemy or air-thrown street prop plummeting down from Hei's release height!
            Vector3 meteorPos = default;
            bool hasMeteor = false;
            if (w.ThrownUnitId >= 0)
            {
                var thrownEntry = FindUnitEntryById(w.ThrownUnitId);
                if (thrownEntry?.Transform != null && (ownHero || (!thrownEntry.HiddenByFog && !thrownEntry.MeshHidden)))
                {
                    meteorPos = thrownEntry.Transform.position + Vector3.up * 1.00f;
                    hasMeteor = true;
                }
            }
            else if (drawnWorld != null)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.SourceId != unit.Id || p.MapPropId < 0 || !HeiQRecast.IsSpinThrowVariant(p.Variant))
                        continue;
                    if (!ownHero && !IsPointVisible(p.Position)) continue;
                    if (mapPropViews != null && mapPropViews.TryGetPropVisual(p.MapPropId, out _, out var propBounds, out _, out _))
                    {
                        meteorPos = propBounds.center;
                        hasMeteor = true;
                    }
                    break;
                }
            }

            if (hasMeteor)
            {
                if (!hv.HasLastSpinOrbitPos)
                {
                    hv.LastSpinOrbitWorld = meteorPos;
                    hv.HasLastSpinOrbitPos = true;
                    hv.NextSpinTrailIn = 0.02f;
                }
                else
                {
                    hv.NextSpinTrailIn -= dt;
                    if (hv.NextSpinTrailIn <= 0f)
                    {
                        hv.NextSpinTrailIn = 0.032f;
                        if ((meteorPos - hv.LastSpinOrbitWorld).sqrMagnitude > 0.08f)
                            SpawnHeiBlinkTrace(hv.LastSpinOrbitWorld, meteorPos, duration: 0.24f);
                        if (EnsureHeiShadowAssets())
                            SpawnHeiShadowWisp(meteorPos, Vector3.up * 0.9f, scale: 0.52f, duration: 0.22f, intensity: 0.72f);
                        hv.LastSpinOrbitWorld = meteorPos;
                    }
                }
                return;
            }

            hv.HasLastSpinOrbitPos = false;
            hv.PlayedMidSpinWhoosh = false;
            hv.NextSpinTrailIn = 0f;
        }
    }
}
