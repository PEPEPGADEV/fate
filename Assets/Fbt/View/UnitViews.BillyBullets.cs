using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        readonly struct BillyBulletBodySpec
        {
            public readonly float Length;
            public readonly float Radius;
            public readonly float SpinRate;
            public readonly bool IsHeavy;

            public BillyBulletBodySpec(float length, float radius, float spinRate, bool isHeavy)
            {
                Length = length;
                Radius = radius;
                SpinRate = spinRate;
                IsHeavy = isHeavy;
            }
        }

        // Physical dimensions in Unity meters (1 m = 100 sim u) tuned for sleek revolver/rifle proportions
        // while staying unmistakably readable from MOBA camera height and in Metal Bat's 0.12x slow-motion zone.
        static readonly BillyBulletBodySpec[] BillyBulletBodySpecs =
        {
            // 0: Normal (basic attack, Q normal + ricochet)
            new BillyBulletBodySpec(0.56f, 0.074f, 26f, false),
            // 1: Empowered (Q+D, E+D fan)
            new BillyBulletBodySpec(0.60f, 0.078f, 32f, false),
            // 2: Pellet (W normal 6-pellet spread; scale=1.15 -> ~0.41m x 0.12m)
            new BillyBulletBodySpec(0.36f, 0.054f, 24f, false),
            // 3: PelletEmpowered (W+D 6-pellet spread)
            new BillyBulletBodySpec(0.39f, 0.058f, 28f, false),
            // 4: HeavySlug (W normal breakable heavy round)
            new BillyBulletBodySpec(0.74f, 0.104f, 18f, true),
            // 5: HeavySlugEmpowered (W+D breakable heavy round)
            new BillyBulletBodySpec(0.78f, 0.108f, 22f, true),
            // 6: Highnoon (R normal standoff tracer)
            new BillyBulletBodySpec(0.64f, 0.078f, 34f, false),
            // 7: HighnoonEmpowered (R+D standoff tracer)
            new BillyBulletBodySpec(0.68f, 0.082f, 38f, false),
            // 8: Thunderer (T ambush 3-shot, G Six-Shot Hollow Sight)
            new BillyBulletBodySpec(0.68f, 0.084f, 40f, false),
        };

        struct BillyBulletTemplateVert
        {
            public Vector3 Pos;
            public Vector3 Normal;
            public float AxialU;
            public float RadialV;
            public float Zone;
        }

        const int BillyBulletRadialSegs = 14;
        const float BillyBulletNearCamHideDistSq = 0.72f * 0.72f;

        static BillyBulletTemplateVert[] billyBulletTemplateVerts;
        static int[] billyBulletTemplateTris;
        static Material billyBulletMat;
        static readonly int BillyBulletPhaseId = Shader.PropertyToID("_Phase");
        static readonly int BillyBulletIntensityId = Shader.PropertyToID("_Intensity");

        static readonly List<Vector3> bbVerts = new List<Vector3>(2048);
        static readonly List<Vector3> bbNormals = new List<Vector3>(2048);
        static readonly List<Vector4> bbUv0 = new List<Vector4>(2048);
        static readonly List<Color> bbCols = new List<Color>(2048);
        static readonly List<int> bbTris = new List<int>(6144);

        [System.NonSerialized] Mesh billyBulletMesh;
        [System.NonSerialized] MeshRenderer billyBulletMr;

        static void EnsureBillyBulletAssets()
        {
            if (billyBulletTemplateVerts == null) BuildBillyBulletTemplate();
            if (billyBulletMat != null) return;

            var refMat = Resources.Load<Material>("Vfx/BillyBulletRef");
            var sh = (refMat != null && refMat.shader != null) ? refMat.shader : Shader.Find("Fbt/BillyBullet");
            if (sh == null) return;

            billyBulletMat = new Material(sh)
            {
                name = "BillyBulletBody",
                hideFlags = HideFlags.HideAndDontSave,
            };
            billyBulletMat.SetFloat(BillyBulletIntensityId, 1.15f);
        }

        static void DisposeBillyBulletAssets()
        {
            DestroyRuntimeObj(ref billyBulletMat);
        }

        void EnsureBillyBulletRenderer(Transform parent)
        {
            EnsureBillyBulletAssets();
            if (billyBulletMat == null || billyBulletMr != null || parent == null) return;

            billyBulletMesh = CreateDynamicBillyMesh("BillyBulletBodyMesh");
            billyBulletMr = CreateBillyTrailRenderer(parent, "BulletBodyPass", billyBulletMesh, billyBulletMat);
        }

        void DestroyBillyBulletRenderer()
        {
            DestroyRuntimeObj(ref billyBulletMesh);
            billyBulletMr = null;
        }

        void ClearBillyBulletMesh()
        {
            if (billyBulletMesh != null) billyBulletMesh.Clear(false);
            if (billyBulletMr != null) billyBulletMr.enabled = false;
        }

        static void BuildBillyBulletTemplate()
        {
            // Normalized revolver bullet profile along +Z (nose at +0.52, recessed tracer cup base at -0.48),
            // max radial extent 1.0. Pairs of adjacent stations with identical (z, r) create crisp machined creases.
            // Format: (z, radius, axialU, zone [0=tracer cup, 0.5=cannelure, 1=metallic jacket], slopeDrDz)
            var rings = new (float z, float r, float u, float zone, float nr, float nz)[]
            {
                // Rear recessed incandescent tracer base (facing -Z)
                (-0.47f, 0.000f, 0.00f, 0.00f, 0.00f, -1.00f),
                (-0.46f, 0.660f, 0.02f, 0.00f, 0.00f, -1.00f),
                // Boat-tail bevel rim
                (-0.46f, 0.760f, 0.04f, 1.00f, 0.78f, -0.62f),
                (-0.38f, 0.960f, 0.12f, 1.00f, 0.94f, -0.34f),
                (-0.27f, 1.000f, 0.23f, 1.00f, 1.00f,  0.00f),
                // Machined crimp cannelure groove (recessed band for strong silhouette/color break)
                (-0.25f, 0.865f, 0.25f, 0.50f, 0.96f,  0.28f),
                (-0.17f, 0.865f, 0.33f, 0.50f, 0.96f, -0.28f),
                (-0.15f, 1.000f, 0.35f, 1.00f, 1.00f,  0.00f),
                // Cylindrical driving band -> tangent ogive nose
                (-0.02f, 1.000f, 0.48f, 1.00f, 0.99f,  0.08f),
                ( 0.12f, 0.955f, 0.62f, 1.00f, 0.94f,  0.34f),
                ( 0.26f, 0.815f, 0.76f, 1.00f, 0.83f,  0.56f),
                ( 0.38f, 0.575f, 0.88f, 1.00f, 0.68f,  0.73f),
                ( 0.47f, 0.255f, 0.96f, 1.00f, 0.52f,  0.85f),
                // Smooth bullet nose apex (+Z)
                ( 0.52f, 0.000f, 1.00f, 1.00f, 0.00f,  1.00f),
            };

            int ringCount = rings.Length;
            int stride = BillyBulletRadialSegs + 1;
            var verts = new List<BillyBulletTemplateVert>(ringCount * stride);
            var tris = new List<int>((ringCount - 1) * BillyBulletRadialSegs * 6);

            for (int rIdx = 0; rIdx < ringCount; rIdx++)
            {
                var ring = rings[rIdx];
                for (int s = 0; s <= BillyBulletRadialSegs; s++)
                {
                    float rv = (float)s / BillyBulletRadialSegs;
                    float ang = rv * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    var n = new Vector3(ca * ring.nr, sa * ring.nr, ring.nz);
                    if (n.sqrMagnitude > 1e-6f) n.Normalize();
                    else n = Vector3.forward;

                    verts.Add(new BillyBulletTemplateVert
                    {
                        Pos = new Vector3(ca * ring.r, sa * ring.r, ring.z),
                        Normal = n,
                        AxialU = ring.u,
                        RadialV = rv,
                        Zone = ring.zone,
                    });
                }
            }

            for (int rIdx = 0; rIdx + 1 < ringCount; rIdx++)
            {
                int rowA = rIdx * stride;
                int rowB = (rIdx + 1) * stride;
                bool degA = rings[rIdx].r <= 1e-4f;
                bool degB = rings[rIdx + 1].r <= 1e-4f;
                for (int s = 0; s < BillyBulletRadialSegs; s++)
                {
                    int a0 = rowA + s;
                    int a1 = rowA + s + 1;
                    int b0 = rowB + s;
                    int b1 = rowB + s + 1;
                    // Outward-facing CW winding for left-handed Unity (+X right, +Y up, +Z forward)
                    if (!degA)
                    {
                        tris.Add(a0); tris.Add(a1); tris.Add(b1);
                    }
                    if (!degB)
                    {
                        tris.Add(a0); tris.Add(b1); tris.Add(b0);
                    }
                }
            }

            billyBulletTemplateVerts = verts.ToArray();
            billyBulletTemplateTris = tris.ToArray();
        }

        bool EmitBillyBulletsBatch(Vector3 camPos, out Vector3 bMin, out Vector3 bMax)
        {
            bbVerts.Clear();
            bbNormals.Clear();
            bbUv0.Clear();
            bbCols.Clear();
            bbTris.Clear();
            bMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            bMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            if (billyBulletTemplateVerts == null || billyBulletMat == null) return false;

            var tVerts = billyBulletTemplateVerts;
            var tTris = billyBulletTemplateTris;
            int vCount = tVerts.Length;
            int iCount = tTris.Length;

            for (int i = 0; i < billyTrails.Count; i++)
            {
                var tr = billyTrails[i];
                if (!tr.Live || tr.Hidden || !tr.ShowBulletModel) continue;

                Vector3 center = tr.HeadPos;
                if ((center - camPos).sqrMagnitude < BillyBulletNearCamHideDistSq) continue;

                Vector3 fwd = tr.LastDir;
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                else fwd.Normalize();

                Vector3 refUp = Mathf.Abs(fwd.y) > 0.94f ? Vector3.right : Vector3.up;
                Vector3 baseRight = Vector3.Cross(refUp, fwd);
                if (baseRight.sqrMagnitude < 1e-6f) baseRight = Vector3.right;
                else baseRight.Normalize();
                Vector3 baseUp = Vector3.Cross(fwd, baseRight).normalized;

                float cs = Mathf.Cos(tr.HeadSpin);
                float sn = Mathf.Sin(tr.HeadSpin);
                Vector3 right = baseRight * cs + baseUp * sn;
                Vector3 up = -baseRight * sn + baseUp * cs;

                ref readonly var trailSpec = ref BillyTrailSpecs[(int)tr.Style];
                ref readonly var bodySpec = ref BillyBulletBodySpecs[(int)tr.Style];

                float scale = Mathf.Clamp(tr.Scale, 0.75f, 1.38f);
                float rad = bodySpec.Radius * scale;
                float len = bodySpec.Length * scale;
                float invRad = 1f / Mathf.Max(1e-4f, rad);
                float invLen = 1f / Mathf.Max(1e-4f, len);

                // Smoothly boost rim/glow visibility when slowed (e.g. Metal Bat Batter's Eye 0.12x zone).
                float slowGlow = Mathf.Clamp01((0.85f - tr.SlowScale) / 0.65f);
                float heavyFlag = bodySpec.IsHeavy ? 1f : 0f;
                var col = new Color(trailSpec.EmpMix, trailSpec.ThunderMix, trailSpec.HeatScale, slowGlow);

                int baseVert = bbVerts.Count;
                for (int v = 0; v < vCount; v++)
                {
                    var tv = tVerts[v];
                    Vector3 wp = center
                        + right * (tv.Pos.x * rad)
                        + up * (tv.Pos.y * rad)
                        + fwd * (tv.Pos.z * len);

                    // Inverse-transpose normal transform for non-uniform (rad, rad, len) scaling
                    Vector3 wn = right * (tv.Normal.x * invRad)
                        + up * (tv.Normal.y * invRad)
                        + fwd * (tv.Normal.z * invLen);
                    float nSq = wn.sqrMagnitude;
                    wn = nSq > 1e-8f ? wn / Mathf.Sqrt(nSq) : fwd;

                    bMin = Vector3.Min(bMin, wp);
                    bMax = Vector3.Max(bMax, wp);

                    bbVerts.Add(wp);
                    bbNormals.Add(wn);
                    bbUv0.Add(new Vector4(tv.AxialU, tv.RadialV, tv.Zone, heavyFlag));
                    bbCols.Add(col);
                }

                for (int t = 0; t < iCount; t++)
                    bbTris.Add(baseVert + tTris[t]);
            }

            return bbVerts.Count >= 3 && bbTris.Count >= 3;
        }

        void UploadBillyBulletMesh(bool hasBullets, Vector3 bMin, Vector3 bMax)
        {
            if (billyBulletMesh == null) return;
            UploadBillySimpleMesh(billyBulletMesh, billyBulletMr, null, hasBullets,
                bbVerts, bbNormals, bbUv0, bbCols, bbTris, bMin, bMax);
            if (billyBulletMat != null)
                billyBulletMat.SetFloat(BillyBulletPhaseId, billyTrailPhase);
        }
    }
}
