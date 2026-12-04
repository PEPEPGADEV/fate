using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Volumetric Mang (望) light rings mounted directly on Vespa's active weapon bone (katana or harpoon).
        // Each ring stacks three Fresnel-profiled 3D torus shells (hot white-gold core + volumetric inner halo +
        // wide outer bloom) plus gently orbiting golden light motes, switched frame-accurately in LateUpdate.
        const int VespaMangMaxRings = 2;
        const int MangMotesPerRing = 10;

        static Mesh mangCoreMesh, mangHaloMesh, mangBloomMesh;
        static Material mangCoreMat, mangHaloMat, mangBloomMat, mangMoteMat;
        static readonly int MangPhaseId = Shader.PropertyToID("_Phase");
        static readonly int MangIntensityId = Shader.PropertyToID("_Intensity");
        static readonly float[] MangShellBaseIntensities = { 1.05f, 0.92f, 0.52f };
        const float HarpoonIntensityBoost = 1.38f;

        // Verified against vespa.fbx bind pose:
        // - katana bone (+X axis): handle [-0.19..+0.27], blade [+0.27..+1.35] -> mid blade = +0.76
        // - weapon bone (harpoon, +X axis): shaft [-0.51..+0.61], head/blade [+0.61..+1.35] -> near tip = +1.12
        static readonly float[] KatanaSingleX = { 0.76f };
        static readonly float[] KatanaDoubleX = { 0.62f, 0.94f };
        static readonly float[] KatanaSingleRadius = { 0.185f };
        static readonly float[] KatanaDoubleRadius = { 0.185f, 0.16f };

        static readonly float[] HarpoonSingleX = { 1.12f };
        static readonly float[] HarpoonDoubleX = { 0.96f, 1.24f };
        static readonly float[] HarpoonSingleRadius = { 0.195f };
        static readonly float[] HarpoonDoubleRadius = { 0.20f, 0.17f };

        sealed class MangRingRig
        {
            public GameObject Root;
            public Transform[] Rings = new Transform[VespaMangMaxRings];
            public Renderer[][] RingRenderers = new Renderer[VespaMangMaxRings][];
            public Transform[][] Motes = new Transform[VespaMangMaxRings][];
            public float[] MoteBaseAngles = new float[VespaMangMaxRings * MangMotesPerRing];
            public float[] MoteRadialOffsets = new float[VespaMangMaxRings * MangMotesPerRing];
            public float[] MoteAxialOffsets = new float[VespaMangMaxRings * MangMotesPerRing];
            public float[] MoteSpeeds = new float[VespaMangMaxRings * MangMotesPerRing];
            public float[] MoteSizes = new float[VespaMangMaxRings * MangMotesPerRing];
            public Transform BoundParent;
            public int ShownStacks;
            public bool UsingHarpoon;
            public float Phase;
            public bool Visible;
        }

        static bool EnsureMangAssets()
        {
            if (mangCoreMesh != null && mangCoreMat != null) return true;
            var shader = Shader.Find("Fbt/MangRing");
            if (shader == null)
            {
                var refMat = Resources.Load<Material>("Vfx/MangRingRef");
                if (refMat != null) shader = refMat.shader;
            }
            if (shader == null) return false;

            if (mangCoreMesh == null) mangCoreMesh = BuildMangTorusMesh(1f, 0.056f, 48, 16);
            if (mangHaloMesh == null) mangHaloMesh = BuildMangTorusMesh(1f, 0.16f, 44, 16);
            if (mangBloomMesh == null) mangBloomMesh = BuildMangTorusMesh(1f, 0.30f, 36, 14);

            if (mangCoreMat == null)
            {
                mangCoreMat = CreateMangMaterial(shader,
                    new Color(3.2f, 2.95f, 2.20f, 1.0f),
                    new Color(2.6f, 1.85f, 0.32f, 1.0f),
                    falloffPower: 0.65f, intensity: 1.05f, mode: 0f);
            }
            if (mangHaloMat == null)
            {
                mangHaloMat = CreateMangMaterial(shader,
                    new Color(2.5f, 2.05f, 0.65f, 0.85f),
                    new Color(2.1f, 1.15f, 0.06f, 0.85f),
                    falloffPower: 2.05f, intensity: 0.92f, mode: 0f);
            }
            if (mangBloomMat == null)
            {
                mangBloomMat = CreateMangMaterial(shader,
                    new Color(2.0f, 1.45f, 0.22f, 0.50f),
                    new Color(1.6f, 0.82f, 0.04f, 0.40f),
                    falloffPower: 3.1f, intensity: 0.52f, mode: 0f);
            }
            if (mangMoteMat == null)
            {
                mangMoteMat = CreateMangMaterial(shader,
                    new Color(3.0f, 2.8f, 2.0f, 1.0f),
                    new Color(2.4f, 1.55f, 0.15f, 1.0f),
                    falloffPower: 1.0f, intensity: 1.0f, mode: 1f);
            }
            return true;
        }

        static Material CreateMangMaterial(Shader shader, Color core, Color edge, float falloffPower, float intensity, float mode)
        {
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetColor("_CoreColor", core);
            mat.SetColor("_EdgeColor", edge);
            mat.SetFloat("_FalloffPower", falloffPower);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Mode", mode);
            return mat;
        }

        static Mesh BuildMangQuadMesh()
        {
            var mesh = new Mesh { name = "VespaMangMoteQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            mesh.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh mangMoteQuadMesh;

        /// <summary>
        /// Builds a 3D torus in the YZ plane encircling the weapon's local +X blade axis, with major radius
        /// <paramref name="majorRadius"/> and tube cross-section radius <paramref name="tubeRadius"/>.
        /// </summary>
        internal static Mesh BuildMangTorusMesh(float majorRadius, float tubeRadius, int majorSegments, int minorSegments)
        {
            int vertCount = (majorSegments + 1) * (minorSegments + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[majorSegments * minorSegments * 6];

            int vi = 0;
            for (int i = 0; i <= majorSegments; i++)
            {
                float u = (float)i / majorSegments;
                float theta = u * Mathf.PI * 2f;
                float cosT = Mathf.Cos(theta);
                float sinT = Mathf.Sin(theta);
                // Center of tube on YZ circle around +X axis
                var ringDir = new Vector3(0f, cosT, sinT);
                var ringCenter = ringDir * majorRadius;

                for (int j = 0; j <= minorSegments; j++)
                {
                    float v = (float)j / minorSegments;
                    float phi = v * Mathf.PI * 2f;
                    float cosP = Mathf.Cos(phi);
                    float sinP = Mathf.Sin(phi);
                    // Outward tube normal in (ringDir, +X) plane
                    var nrm = ringDir * cosP + Vector3.right * sinP;
                    verts[vi] = ringCenter + nrm * tubeRadius;
                    norms[vi] = nrm;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int stride = minorSegments + 1;
            for (int i = 0; i < majorSegments; i++)
            {
                for (int j = 0; j < minorSegments; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = a; tris[ti++] = d; tris[ti++] = c;
                }
            }

            var mesh = new Mesh { name = $"VespaMangTorus_{tubeRadius:F3}", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static void ResolveVespaWeaponBones(Entry e, VespaLoadoutView vv)
        {
            if (vv.WeaponBonesSearched || e.Transform == null) return;
            vv.WeaponBonesSearched = true;
            var all = e.Transform.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                switch (t.name)
                {
                    case "katana": vv.KatanaBone = t; break;
                    case "weapon": vv.HarpoonBone = t; break;
                    case "hand.R": vv.HandRBone = t; break;
                    case "scabbard": vv.ScabbardBone = t; break;
                }
            }
        }

        /// <summary>
        /// Determines whether Vespa is currently wielding the harpoon (vs katana) by checking evaluated bone proximity
        /// to <c>hand.R</c> and <c>scabbard</c>, respecting whether the harpoon is currently in hand.
        /// </summary>
        internal static bool IsVespaHarpoonActiveInHand(
            Transform harpoonBone, Transform katanaBone, Transform handRBone, Transform scabbardBone, bool harpoonInHand)
        {
            if (!harpoonInHand || harpoonBone == null || handRBone == null) return false;
            if (katanaBone == null) return true;
            float wDist = Vector3.Distance(harpoonBone.position, handRBone.position);
            if (wDist > 0.14f) return false;
            float kDist = Vector3.Distance(katanaBone.position, handRBone.position);
            if (kDist > 0.14f) return true;
            return scabbardBone != null && Vector3.Distance(katanaBone.position, scabbardBone.position) < 0.24f;
        }

        static MangRingRig CreateMangRingRig(int unitId)
        {
            if (!EnsureMangAssets()) return null;
            if (mangMoteQuadMesh == null) mangMoteQuadMesh = BuildMangQuadMesh();

            var rig = new MangRingRig { Root = new GameObject($"VespaMangRings {unitId}") };
            var rng = new System.Random(unitId * 7919 + 1337);
            for (int r = 0; r < VespaMangMaxRings; r++)
            {
                var ringGo = new GameObject($"MangRing_{r}");
                ringGo.transform.SetParent(rig.Root.transform, false);
                rig.Rings[r] = ringGo.transform;

                var layers = new Renderer[3];
                layers[0] = AddMangShell(ringGo.transform, "Core", mangCoreMesh, mangCoreMat);
                layers[1] = AddMangShell(ringGo.transform, "Halo", mangHaloMesh, mangHaloMat);
                layers[2] = AddMangShell(ringGo.transform, "Bloom", mangBloomMesh, mangBloomMat);
                rig.RingRenderers[r] = layers;

                var motes = new Transform[MangMotesPerRing];
                for (int m = 0; m < MangMotesPerRing; m++)
                {
                    int idx = r * MangMotesPerRing + m;
                    rig.MoteBaseAngles[idx] = (m / (float)MangMotesPerRing) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.45f;
                    rig.MoteRadialOffsets[idx] = 0.84f + (float)rng.NextDouble() * 0.44f;
                    rig.MoteAxialOffsets[idx] = ((float)rng.NextDouble() - 0.5f) * 0.34f;
                    rig.MoteSpeeds[idx] = (0.45f + (float)rng.NextDouble() * 0.75f) * (m % 2 == 0 ? 1f : -1f);
                    rig.MoteSizes[idx] = 0.048f + (float)rng.NextDouble() * 0.048f;

                    var moteGo = new GameObject($"Mote_{m}");
                    moteGo.transform.SetParent(ringGo.transform, false);
                    var mf = moteGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = mangMoteQuadMesh;
                    var mr = moteGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mangMoteMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    motes[m] = moteGo.transform;
                }
                rig.Motes[r] = motes;
                ringGo.SetActive(false);
            }
            rig.Root.SetActive(false);
            return rig;
        }

        static Renderer AddMangShell(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        internal static bool IsVespaMangVisibleForClip(string clip, bool flurryActive)
        {
            if (flurryActive) return true;
            if (string.IsNullOrEmpty(clip)) return false;
            return clip != "lancer2_idle"
                && clip != "lancer2_idle_true"
                && clip != "lancer2_walk"
                && clip != "lancer2_walk1"
                && clip != "lancer2_death"
                && clip != "idle"
                && clip != "walk"
                && clip != "death";
        }

        void LateUpdate()
        {
            StepVespaComboPoses();
            StepLiShuwenTPoses();
            StepDecapitations();
            StepBisections();
            StepVespaMangRings();
            StepVespaShinAuras();
            StepLeiHengLateUpdate();
        }

        void StepVespaMangRings()
        {
            var cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!(e.LoadoutView is VespaLoadoutView vv)) continue;
                var unit = e.CurrentUnit;
                int stacks = 0;
                if (unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden
                    && e.Transform != null && e.Transform.gameObject.activeSelf
                    && IsVespaMangVisibleForClip(e.Clip, VespaF.Of(unit)?.FlurryActive == true || VespaCombo.Of(unit)?.Active == true))
                {
                    var mang = MangModifier.Of(unit);
                    if (mang != null && mang.Stacks > 0)
                        stacks = Mathf.Min(VespaMangMaxRings, mang.Stacks);
                }

                if (stacks <= 0)
                {
                    if (vv.MangRig != null && vv.MangRig.Visible)
                    {
                        vv.MangRig.Visible = false;
                        vv.MangRig.ShownStacks = 0;
                        vv.MangRig.Root.SetActive(false);
                    }
                    continue;
                }

                ResolveVespaWeaponBones(e, vv);
                var t = VespaT.Of(unit);
                var vc = VespaCombo.Of(unit);
                bool harpoonInHand = (t == null || t.State == VespaHarpoonState.InHand) && (vc == null || !vc.HarpoonDetached);
                bool useHarpoon = IsVespaHarpoonActiveInHand(vv.HarpoonBone, vv.KatanaBone, vv.HandRBone, vv.ScabbardBone, harpoonInHand);
                Transform weaponBone = useHarpoon ? vv.HarpoonBone : (vv.KatanaBone != null ? vv.KatanaBone : vv.HarpoonBone);
                if (weaponBone == null) continue;

                if (vv.MangRig == null)
                    vv.MangRig = CreateMangRingRig(unit.Id);
                var rig = vv.MangRig;
                if (rig == null || rig.Root == null) continue;

                if (rig.BoundParent != weaponBone)
                {
                    rig.BoundParent = weaponBone;
                    rig.Root.transform.SetParent(weaponBone, false);
                    rig.Root.transform.localPosition = Vector3.zero;
                    rig.Root.transform.localRotation = Quaternion.identity;
                    rig.Root.transform.localScale = Vector3.one;
                }

                if (!rig.Visible)
                {
                    rig.Visible = true;
                    rig.Root.SetActive(true);
                }

                if (!wasWorldPaused && frameDt > 0f)
                    rig.Phase += frameDt * ResolveUnitClock(i);

                float[] xs = useHarpoon
                    ? (stacks == 1 ? HarpoonSingleX : HarpoonDoubleX)
                    : (stacks == 1 ? KatanaSingleX : KatanaDoubleX);
                float[] radii = useHarpoon
                    ? (stacks == 1 ? HarpoonSingleRadius : HarpoonDoubleRadius)
                    : (stacks == 1 ? KatanaSingleRadius : KatanaDoubleRadius);

                if (block == null) block = new MaterialPropertyBlock();
                for (int r = 0; r < VespaMangMaxRings; r++)
                {
                    bool ringOn = r < stacks;
                    var ringTr = rig.Rings[r];
                    if (ringTr.gameObject.activeSelf != ringOn) ringTr.gameObject.SetActive(ringOn);
                    if (!ringOn) continue;

                    float breathe = 1f + 0.035f * Mathf.Sin(rig.Phase * 4.2f + r * 1.9f);
                    float radius = radii[r] * breathe;
                    ringTr.localPosition = new Vector3(xs[r], 0f, 0f);
                    float tiltY = (r == 0 ? 1f : -1f) * (3.5f * Mathf.Sin(rig.Phase * 2.4f + r * 1.4f));
                    float tiltZ = (r == 0 ? -1f : 1f) * (3.5f * Mathf.Cos(rig.Phase * 2.1f + r * 1.7f));
                    ringTr.localRotation = Quaternion.Euler(0f, tiltY, tiltZ);
                    ringTr.localScale = Vector3.one * radius;

                    float intensityMult = useHarpoon ? HarpoonIntensityBoost : 1f;
                    var renderers = rig.RingRenderers[r];
                    for (int l = 0; l < renderers.Length; l++)
                    {
                        block.Clear();
                        block.SetFloat(MangPhaseId, rig.Phase + r * 2.3f);
                        block.SetFloat(MangIntensityId, MangShellBaseIntensities[l] * intensityMult);
                        renderers[l].SetPropertyBlock(block);
                    }

                    var motes = rig.Motes[r];
                    for (int m = 0; m < motes.Length; m++)
                    {
                        int idx = r * MangMotesPerRing + m;
                        float ang = rig.MoteBaseAngles[idx] + rig.Phase * rig.MoteSpeeds[idx];
                        float radial = rig.MoteRadialOffsets[idx] + 0.08f * Mathf.Sin(rig.Phase * 3.1f + idx);
                        float axial = rig.MoteAxialOffsets[idx] + 0.07f * Mathf.Cos(rig.Phase * 2.7f + idx * 1.3f);
                        var moteTr = motes[m];
                        moteTr.localPosition = new Vector3(axial, Mathf.Cos(ang) * radial, Mathf.Sin(ang) * radial);
                        moteTr.rotation = camRot;
                        float twinkle = 0.65f + 0.35f * Mathf.Sin(rig.Phase * 6.5f + idx * 2.1f);
                        moteTr.localScale = Vector3.one * (rig.MoteSizes[idx] * twinkle / Mathf.Max(0.05f, radius));
                    }
                }

                rig.ShownStacks = stacks;
                rig.UsingHarpoon = useHarpoon;
            }
        }

        static void HideMangRig(VespaLoadoutView vv)
        {
            if (vv.MangRig == null) return;
            vv.MangRig.Visible = false;
            vv.MangRig.ShownStacks = 0;
            if (vv.MangRig.Root != null) vv.MangRig.Root.SetActive(false);
        }

        static void CleanupMangRig(VespaLoadoutView vv)
        {
            if (vv.MangRig != null)
            {
                if (vv.MangRig.Root != null) Destroy(vv.MangRig.Root);
                vv.MangRig = null;
            }
            vv.KatanaBone = null;
            vv.HarpoonBone = null;
            vv.HandRBone = null;
            vv.ScabbardBone = null;
            vv.WeaponBonesSearched = false;
        }

        static void DisposeSharedMangAssets()
        {
            if (mangCoreMesh != null) { Destroy(mangCoreMesh); mangCoreMesh = null; }
            if (mangHaloMesh != null) { Destroy(mangHaloMesh); mangHaloMesh = null; }
            if (mangBloomMesh != null) { Destroy(mangBloomMesh); mangBloomMesh = null; }
            if (mangMoteQuadMesh != null) { Destroy(mangMoteQuadMesh); mangMoteQuadMesh = null; }
            if (mangCoreMat != null) { Destroy(mangCoreMat); mangCoreMat = null; }
            if (mangHaloMat != null) { Destroy(mangHaloMat); mangHaloMat = null; }
            if (mangBloomMat != null) { Destroy(mangBloomMat); mangBloomMat = null; }
            if (mangMoteMat != null) { Destroy(mangMoteMat); mangMoteMat = null; }
        }
    }
}
