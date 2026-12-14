using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HeiTetherPulseDuration = 0.26f;
        const int HeiQShootSegs = 14;
        const int HeiQTetherSegs = 16;
        const int HeiQSnareLoopSegs = 20;

        static Mesh heiQSnareDartMesh;
        static Mesh heiQCinchClaspMesh;
        static Material heiQDartSteelMat;

        sealed class HeiQShootWireRig
        {
            public GameObject Root;
            public Mesh TubeMesh;
            public Vector3[] Spine;
            public Vector3[] Verts;
            public Vector3[] Normals;
            public Transform DartTip;
            public ElectricQuadSlot FrontArc;
            public ElectricQuadSlot BackArc;
            public ElectricQuadSlot TipSpark;
            public ElectricQuadSlot TipCorona;
            public int ProjectileId = -1;
            public float Phase;
        }

        sealed class HeiTetherWireRig
        {
            public GameObject Root;
            public Mesh TubeMesh;
            public Vector3[] Spine;
            public Vector3[] Verts;
            public Vector3[] Normals;
            public GameObject SnareGoA;
            public GameObject SnareGoB;
            public Mesh SnareMeshA;
            public Vector3[] SnareSpineA;
            public Vector3[] SnareVertsA;
            public Vector3[] SnareNormsA;
            public Mesh SnareMeshB;
            public Vector3[] SnareSpineB;
            public Vector3[] SnareVertsB;
            public Vector3[] SnareNormsB;
            public Transform CinchClasp;
            public ElectricQuadSlot SurgeRibbonA;
            public ElectricQuadSlot SurgeRibbonB;
            public ElectricQuadSlot KnotSpark;
            public ElectricQuadSlot TorsoCoronaA;
            public ElectricQuadSlot TorsoCoronaB;
            public float PulseAge;
            public float TwangAge;
            public float Phase;
            public int LastUnitTargetId = -1;
            public int PullTrailTargetId = -1;
            public float PullTrailRemaining;
        }

        sealed class HeiQElectricSnapFx
        {
            public GameObject Root;
            public ElectricQuadSlot CoronaA;
            public ElectricQuadSlot CoronaB;
            public ElectricQuadSlot StarCore;
            public ElectricQuadSlot ForkA;
            public ElectricQuadSlot ForkB;
            public Vector3 Center;
            public Vector3 ForkDirA;
            public Vector3 ForkDirB;
            public float Scale;
            public float Elapsed;
            public float Duration;
            public int Seed;
            public bool SteelTint;
            public bool Active;
        }

        readonly List<HeiQElectricSnapFx> heiQElectricSnaps = new List<HeiQElectricSnapFx>(8);
        int heiQSnapSeed;

        static readonly Color HeiQSteelRicochetOuter = new Color(0.55f, 0.85f, 1.35f, 1f);
        static readonly Color HeiQSteelRicochetCore = new Color(2.80f, 3.20f, 3.80f, 1f);

        static void DisposeSharedHeiQAssets()
        {
            DestroyRuntimeObj(ref heiQSnareDartMesh);
            DestroyRuntimeObj(ref heiQCinchClaspMesh);
            DestroyRuntimeObj(ref heiQDartSteelMat);
        }

        void ClearHeiQFx()
        {
            for (int i = 0; i < heiQElectricSnaps.Count; i++)
                if (heiQElectricSnaps[i].Root != null) Destroy(heiQElectricSnaps[i].Root);
            heiQElectricSnaps.Clear();
        }

        static Material GetHeiQDartSteelMaterial()
        {
            if (heiQDartSteelMat != null) return heiQDartSteelMat;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            heiQDartSteelMat = new Material(sh) { name = "HeiQDartSteelMat", hideFlags = HideFlags.DontSave };
            if (heiQDartSteelMat.HasProperty("_BaseColor")) heiQDartSteelMat.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.20f, 1f));
            if (heiQDartSteelMat.HasProperty("_Metallic")) heiQDartSteelMat.SetFloat("_Metallic", 0.48f);
            if (heiQDartSteelMat.HasProperty("_Smoothness")) heiQDartSteelMat.SetFloat("_Smoothness", 0.74f);
            if (heiQDartSteelMat.HasProperty("_EmissionColor"))
            {
                heiQDartSteelMat.EnableKeyword("_EMISSION");
                heiQDartSteelMat.SetColor("_EmissionColor", new Color(0.05f, 0.13f, 0.22f, 1f));
            }
            return heiQDartSteelMat;
        }

        // Procedural 3D barbed gunmetal cable-snare dart (+Z forward, ~0.58 m long) — reads crisply from gameplay camera height.
        static Mesh GetHeiQSnareDartMesh()
        {
            if (heiQSnareDartMesh != null) return heiQSnareDartMesh;
            var verts = new List<Vector3>(64);
            var tris = new List<int>(180);

            const int sides = 6;
            // Ring profile along +Z: rear ferrule collar -> flared barb shoulder -> tapered needle tip.
            float[] ringZ = { -0.26f, -0.12f, -0.02f, 0.06f, 0.34f };
            float[] ringR = { 0.036f, 0.048f, 0.094f, 0.062f, 0.005f };
            int ringStart = verts.Count;
            for (int r = 0; r < ringZ.Length; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a = (float)s / sides * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * ringR[r], Mathf.Sin(a) * ringR[r], ringZ[r]));
                }
            }
            for (int r = 0; r < ringZ.Length - 1; r++)
            {
                int r0 = ringStart + r * sides;
                int r1 = ringStart + (r + 1) * sides;
                for (int s = 0; s < sides; s++)
                {
                    int sn = (s + 1) % sides;
                    tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r0 + sn);
                    tris.Add(r0 + sn); tris.Add(r1 + s); tris.Add(r1 + sn);
                }
            }

            // 3 swept-back steel anchor barbs around the collar for a razor-sharp grappling-dart silhouette.
            for (int b = 0; b < 3; b++)
            {
                float a = b * (Mathf.PI * 2f / 3f) + 0.35f;
                Vector3 rad = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 tan = new Vector3(-rad.y, rad.x, 0f);
                int idx = verts.Count;
                Vector3 rootFwd = rad * 0.056f + Vector3.forward * 0.07f;
                Vector3 rootBackL = rad * 0.044f - tan * 0.026f - Vector3.forward * 0.07f;
                Vector3 rootBackR = rad * 0.044f + tan * 0.026f - Vector3.forward * 0.07f;
                Vector3 tip = rad * 0.220f - Vector3.forward * 0.22f;
                verts.Add(rootFwd); verts.Add(rootBackL); verts.Add(rootBackR); verts.Add(tip);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 1); tris.Add(idx + 3); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }

            var mesh = new Mesh { name = "HeiQSnareDartMesh", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            heiQSnareDartMesh = mesh;
            return heiQSnareDartMesh;
        }

        // Compact 3D steel cinch clasp sitting at the knot where the Q tether locks into the torso wire coils.
        static Mesh GetHeiQCinchClaspMesh()
        {
            if (heiQCinchClaspMesh != null) return heiQCinchClaspMesh;
            const int sides = 6;
            var verts = new Vector3[sides * 2 + 2];
            var tris = new int[sides * 12];
            for (int s = 0; s < sides; s++)
            {
                float a = (float)s / sides * Mathf.PI * 2f;
                float cx = Mathf.Cos(a) * 0.058f;
                float cy = Mathf.Sin(a) * 0.058f;
                verts[s] = new Vector3(cx, cy, -0.055f);
                verts[sides + s] = new Vector3(cx * 0.86f, cy * 0.86f, 0.055f);
            }
            int capBack = sides * 2;
            int capFront = sides * 2 + 1;
            verts[capBack] = new Vector3(0f, 0f, -0.085f);
            verts[capFront] = new Vector3(0f, 0f, 0.085f);

            int t = 0;
            for (int s = 0; s < sides; s++)
            {
                int sn = (s + 1) % sides;
                tris[t++] = s; tris[t++] = sides + s; tris[t++] = sn;
                tris[t++] = sn; tris[t++] = sides + s; tris[t++] = sides + sn;
                tris[t++] = capBack; tris[t++] = s; tris[t++] = sn;
                tris[t++] = capFront; tris[t++] = sides + sn; tris[t++] = sides + s;
            }
            var mesh = new Mesh { name = "HeiQCinchClaspMesh", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            heiQCinchClaspMesh = mesh;
            return heiQCinchClaspMesh;
        }

        HeiQShootWireRig CreateHeiQShootWireRig()
        {
            EnsureHeiComboElectricAssets();
            var root = new GameObject("HeiQShootWire");
            root.transform.SetParent(transform, false);

            var mesh = CreateHeiSteelTubeMesh("HeiQShootTube", HeiQShootSegs, out var verts, out var norms);
            var tubeGo = new GameObject("SteelTube");
            tubeGo.transform.SetParent(root.transform, false);
            tubeGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = tubeGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetHeiSteelCableMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var dartGo = new GameObject("SnareDart");
            dartGo.transform.SetParent(root.transform, false);
            dartGo.AddComponent<MeshFilter>().sharedMesh = GetHeiQSnareDartMesh();
            var dmr = dartGo.AddComponent<MeshRenderer>();
            dmr.sharedMaterial = GetHeiQDartSteelMaterial();
            dmr.shadowCastingMode = ShadowCastingMode.Off;
            dmr.receiveShadows = false;

            var frontArc = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "ShootArcFront", heiElectricBoltMat) : null;
            var backArc = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "ShootArcBack", heiElectricBoltMat) : null;
            var tipSpark = heiElectricSparkMat != null ? CreateElectricQuadSlot(root.transform, "ShootTipSpark", heiElectricSparkMat) : null;
            var tipCorona = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, "ShootTipCorona", heiElectricCoronaMat) : null;

            root.SetActive(false);
            return new HeiQShootWireRig
            {
                Root = root,
                TubeMesh = mesh,
                Spine = new Vector3[HeiQShootSegs + 1],
                Verts = verts,
                Normals = norms,
                DartTip = dartGo.transform,
                FrontArc = frontArc,
                BackArc = backArc,
                TipSpark = tipSpark,
                TipCorona = tipCorona,
            };
        }

        static void HideHeiQShootWireRig(HeiLoadoutView hv)
        {
            var rig = hv?.QShootRig;
            if (rig == null) return;
            rig.ProjectileId = -1;
            if (rig.FrontArc?.Renderer != null) rig.FrontArc.Renderer.enabled = false;
            if (rig.BackArc?.Renderer != null) rig.BackArc.Renderer.enabled = false;
            if (rig.TipSpark?.Renderer != null) rig.TipSpark.Renderer.enabled = false;
            if (rig.TipCorona?.Renderer != null) rig.TipCorona.Renderer.enabled = false;
            if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
        }

        static void DestroyHeiQShootWireRig(HeiLoadoutView hv)
        {
            if (hv?.QShootRig == null) return;
            HideHeiQShootWireRig(hv);
            if (hv.QShootRig.Root != null) Destroy(hv.QShootRig.Root);
            DestroyRuntimeObj(ref hv.QShootRig.TubeMesh);
            hv.QShootRig = null;
        }

        void UpdateHeiQShootWire(HeiLoadoutView hv, Entry ownerEntry, Unit ownerUnit)
        {
            var drawnWorld = boundClient?.World;
            var q = HeiQ.Of(ownerUnit);
            int qIndex = q != null ? IndexOfAbility(ownerUnit, q) : -1;
            Projectile liveProj = null;
            if (ownerUnit != null && ownerUnit.IsAlive && qIndex >= 0 && drawnWorld != null)
            {
                var projs = drawnWorld.Projectiles;
                for (int i = 0; i < projs.Count; i++)
                {
                    if (projs[i].SourceId == ownerUnit.Id && projs[i].AbilityIndex == qIndex)
                    {
                        liveProj = projs[i];
                        break;
                    }
                }
            }
            if (liveProj == null) { HideHeiQShootWireRig(hv); return; }

            bool ownProj = boundClient != null && IsLocalOwned(drawnWorld, ownerUnit, boundClient.OwnUnitId);
            var simPos = SampleTrackedProjectileSimPos(liveProj, drawnWorld, frameInterpT, ownProj, out _, out _);
            var viewer = boundClient != null ? drawnWorld.GetUnit(boundClient.OwnUnitId) : null;
            bool tipVisible = viewer == null || ownerUnit.Team == viewer.Team || IsPointVisible(simPos);
            if (!tipVisible) { HideHeiQShootWireRig(hv); return; }

            if (hv.QShootRig == null) hv.QShootRig = CreateHeiQShootWireRig();
            var rig = hv.QShootRig;
            bool projSwitched = !rig.Root.activeSelf || rig.ProjectileId != liveProj.Id;
            rig.ProjectileId = liveProj.Id;
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            if (projSwitched) rig.Phase = 0f;
            if (!wasWorldPaused)
                rig.Phase += frameDt * Mathf.Max(0.05f, ownerEntry.CurrentTimeScale);

            Vector3 groundTip = WorldScale.ToWorld(simPos) + Vector3.up * 1.05f;
            Vector3 tipWorld = groundTip;
            Vector3 fwd = new Vector3(liveProj.Direction.X, 0f, liveProj.Direction.Y);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            else fwd.Normalize();

            bool casterVisible = ownerEntry?.Transform != null && !ownerEntry.HiddenByFog && !ownerEntry.MeshHidden;
            Vector3 startPos;
            if (casterVisible)
            {
                bool useLeftHand = hv.PoseRig != null && hv.PoseRig.AirQCastElapsed < HeiAirQCastDuration
                    ? hv.PoseRig.AirQUsesLeftHand
                    : hv.ShowCableThisFrame;
                Transform hand = useLeftHand ? (hv.LeftHandBone ?? hv.HandBone) : hv.HandBone;
                startPos = hand != null ? hand.position : ownerEntry.Transform.position + Vector3.up * 0.95f;
                if (startPos.y > groundTip.y + 0.35f)
                    tipWorld.y = Mathf.Lerp(startPos.y, groundTip.y, Mathf.Clamp01(liveProj.Traveled / Mathf.Min(360f, Mathf.Max(140f, (q?.Range ?? 1150f) * 0.35f))));
            }
            else
            {
                float trailMeters = Mathf.Clamp(liveProj.Traveled * WorldScale.MetersPerUnit, 0.8f, 4.8f);
                startPos = tipWorld - fwd * trailMeters;
            }

            UpdateHeiQShootWireGeometry(rig, startPos, tipWorld, fwd, rig.Phase, Camera.main);
        }

        static void UpdateHeiQShootWireGeometry(HeiQShootWireRig rig, Vector3 startPos, Vector3 tipWorld, Vector3 fwd, float phase, Camera cam)
        {
            Vector3 seg = tipWorld - startPos;
            float dist = seg.magnitude;
            Vector3 dir = dist > 1e-4f ? seg / dist : fwd;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
            else perpA.Normalize();

            var spine = rig.Spine;
            int rows = spine.Length;
            float sag = Mathf.Min(0.05f, dist * 0.007f);
            float whipPhase = phase * 46f;
            for (int i = 0; i < rows; i++)
            {
                float f = (float)i / (rows - 1);
                float env = Mathf.Sin(f * Mathf.PI);
                float whip = Mathf.Sin(f * Mathf.PI * 2.5f - whipPhase) * 0.020f * env;
                spine[i] = Vector3.Lerp(startPos, tipWorld - dir * 0.14f, f)
                    - Vector3.up * (sag * 4f * f * (1f - f)) + perpA * whip;
            }
            FillHeiSteelTubeMesh(rig.TubeMesh, spine, rig.Verts, rig.Normals, dir, perpA, 0.025f, 0.020f);

            if (rig.DartTip != null)
            {
                Quaternion dartRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, phase * 420f);
                rig.DartTip.SetPositionAndRotation(tipWorld, dartRot);
            }

            Vector3 camPos = cam != null ? cam.transform.position : tipWorld + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            int tick = Mathf.FloorToInt(phase * 30f);

            // Two crisp textured zap2x4 lightning ribbons racing right along the flying steel cable.
            if (rig.FrontArc != null)
            {
                if (dist > 0.35f)
                {
                    Vector3 a = spine[Mathf.Clamp((rows - 1) / 3, 0, rows - 2)];
                    Vector3 b = tipWorld + dir * 0.06f;
                    PlaceElectricRibbon(rig.FrontArc, a, b, 0.56f, camPos, pullTowardCam: 0.12f, lengthPad: 1.18f);
                    ApplyElectricBlock(rig.FrontArc, 2f, 4f, (tick * 3 + 1) & 7, (tick & 1) != 0, 1.85f, HeiElecArcOuter, HeiElecArcCore);
                }
                else rig.FrontArc.Renderer.enabled = false;
            }
            if (rig.BackArc != null)
            {
                if (dist > 1.35f)
                {
                    Vector3 a = spine[0];
                    Vector3 b = spine[Mathf.Clamp((rows - 1) * 2 / 3, 1, rows - 1)];
                    PlaceElectricRibbon(rig.BackArc, a, b, 0.44f, camPos, pullTowardCam: 0.10f, lengthPad: 1.16f);
                    ApplyElectricBlock(rig.BackArc, 2f, 4f, (tick * 5 + 4) & 7, (tick & 1) == 0, 1.35f, HeiElecArcOuter, HeiElecArcCore);
                }
                else rig.BackArc.Renderer.enabled = false;
            }

            // Razor-sharp electric spark flash + compact anime corona trailing right behind the steel dart barbs.
            if (rig.TipSpark != null)
            {
                PlaceElectricCard(rig.TipSpark, tipWorld - dir * 0.16f, 0.56f, camPos, camRot, (tick * 73) % 360, pullTowardCam: 0.10f);
                ApplyElectricBlock(rig.TipSpark, 2f, 2f, tick & 3, false, 1.45f, HeiElecBoltOuter, HeiElecBoltCore);
            }
            if (rig.TipCorona != null)
            {
                PlaceElectricCard(rig.TipCorona, tipWorld - dir * 0.22f, 0.72f, camPos, camRot, (tick * 109 + 45) % 360, pullTowardCam: 0.11f);
                ApplyElectricBlock(rig.TipCorona, 4f, 4f, (tick * 3 + 5) & 15, (tick & 2) != 0, 1.35f, HeiElecCoronaOuter, HeiElecCoronaCore);
            }
        }

        HeiTetherWireRig CreateHeiTetherWireRig()
        {
            EnsureHeiComboElectricAssets();
            var root = new GameObject("HeiQTetherWire");
            root.transform.SetParent(transform, false);

            var steelMat = GetHeiSteelCableMaterial();
            var tubeMesh = CreateHeiSteelTubeMesh("HeiQTetherTube", HeiQTetherSegs, out var verts, out var norms);
            CreateHeiTubeChild(root.transform, "SteelTube", tubeMesh, steelMat);

            // Real 3D braided steel torso wrap coils (replaces flat cyan plastic hula-hoop LineRenderers).
            var snareMeshA = CreateHeiSteelTubeMesh("HeiQSnareTubeA", HeiQSnareLoopSegs, out var sVertsA, out var sNormsA);
            var snareGoA = CreateHeiTubeChild(root.transform, "SnareTubeA", snareMeshA, steelMat);
            var snareMeshB = CreateHeiSteelTubeMesh("HeiQSnareTubeB", HeiQSnareLoopSegs, out var sVertsB, out var sNormsB);
            var snareGoB = CreateHeiTubeChild(root.transform, "SnareTubeB", snareMeshB, steelMat);

            var claspGo = new GameObject("SteelCinchClasp");
            claspGo.transform.SetParent(root.transform, false);
            claspGo.AddComponent<MeshFilter>().sharedMesh = GetHeiQCinchClaspMesh();
            var cmr = claspGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = GetHeiQDartSteelMaterial();
            cmr.shadowCastingMode = ShadowCastingMode.Off;
            cmr.receiveShadows = false;

            var surgeA = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "TetherSurgeA", heiElectricBoltMat) : null;
            var surgeB = heiElectricBoltMat != null ? CreateElectricQuadSlot(root.transform, "TetherSurgeB", heiElectricBoltMat) : null;
            var knotSpark = heiElectricSparkMat != null ? CreateElectricQuadSlot(root.transform, "TetherKnotSpark", heiElectricSparkMat) : null;
            var coronaA = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, "TetherTorsoCoronaA", heiElectricCoronaMat) : null;
            var coronaB = heiElectricCoronaMat != null ? CreateElectricQuadSlot(root.transform, "TetherTorsoCoronaB", heiElectricCoronaMat) : null;

            root.SetActive(false);
            return new HeiTetherWireRig
            {
                Root = root,
                TubeMesh = tubeMesh,
                Spine = new Vector3[HeiQTetherSegs + 1],
                Verts = verts,
                Normals = norms,
                SnareGoA = snareGoA,
                SnareGoB = snareGoB,
                SnareMeshA = snareMeshA,
                SnareSpineA = new Vector3[HeiQSnareLoopSegs + 1],
                SnareVertsA = sVertsA,
                SnareNormsA = sNormsA,
                SnareMeshB = snareMeshB,
                SnareSpineB = new Vector3[HeiQSnareLoopSegs + 1],
                SnareVertsB = sVertsB,
                SnareNormsB = sNormsB,
                CinchClasp = claspGo.transform,
                SurgeRibbonA = surgeA,
                SurgeRibbonB = surgeB,
                KnotSpark = knotSpark,
                TorsoCoronaA = coronaA,
                TorsoCoronaB = coronaB,
                PulseAge = 99f,
                TwangAge = 99f,
            };
        }

        static GameObject CreateHeiTubeChild(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        static void HideHeiQTetherWireRig(HeiLoadoutView hv)
        {
            var rig = hv?.TetherRig;
            if (rig == null) return;
            if (rig.SurgeRibbonA?.Renderer != null) rig.SurgeRibbonA.Renderer.enabled = false;
            if (rig.SurgeRibbonB?.Renderer != null) rig.SurgeRibbonB.Renderer.enabled = false;
            if (rig.KnotSpark?.Renderer != null) rig.KnotSpark.Renderer.enabled = false;
            if (rig.TorsoCoronaA?.Renderer != null) rig.TorsoCoronaA.Renderer.enabled = false;
            if (rig.TorsoCoronaB?.Renderer != null) rig.TorsoCoronaB.Renderer.enabled = false;
            if (rig.Root != null && rig.Root.activeSelf) rig.Root.SetActive(false);
        }

        static void DestroyHeiQTetherWireRig(HeiLoadoutView hv)
        {
            if (hv?.TetherRig == null) return;
            HideHeiQTetherWireRig(hv);
            if (hv.TetherRig.Root != null) Destroy(hv.TetherRig.Root);
            DestroyRuntimeObj(ref hv.TetherRig.TubeMesh);
            DestroyRuntimeObj(ref hv.TetherRig.SnareMeshA);
            DestroyRuntimeObj(ref hv.TetherRig.SnareMeshB);
            hv.TetherRig = null;
        }

        void UpdateHeiQTetherWire(HeiLoadoutView hv, Entry ownerEntry, Unit ownerUnit)
        {
            var q = HeiQ.Of(ownerUnit);
            var drawnWorld = boundClient?.World;
            float wireDt = wasWorldPaused ? 0f : frameDt * Mathf.Max(0.05f, ownerEntry != null ? ownerEntry.CurrentTimeScale : 1f);
            if (hv.TetherRig != null && hv.TetherRig.PullTrailRemaining > 0f)
                hv.TetherRig.PullTrailRemaining = Mathf.Max(0f, hv.TetherRig.PullTrailRemaining - wireDt);

            bool unitActive = ownerUnit != null && ownerUnit.IsAlive && q != null && q.HasActiveUnitTether;
            bool pullTrailActive = !unitActive && ownerUnit != null && ownerUnit.IsAlive
                && hv.TetherRig != null && hv.TetherRig.PullTrailTargetId >= 0 && hv.TetherRig.PullTrailRemaining > 0f;
            int searchTargetId = unitActive ? q.TetheredTargetId : (pullTrailActive ? hv.TetherRig.PullTrailTargetId : -1);
            Entry targetEntry = null;
            if (searchTargetId >= 0)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var cand = entries[i];
                    if (cand.CurrentUnit != null && cand.CurrentUnit.Id == searchTargetId
                        && cand.CurrentUnit.IsAlive && cand.Transform != null && !cand.MeshHidden)
                    {
                        targetEntry = cand;
                        break;
                    }
                }
            }
            if (unitActive && hv.TetherRig != null) hv.TetherRig.LastUnitTargetId = q.TetheredTargetId;

            int tetheredPropId = -1;
            bool pullingProp = false;
            if (targetEntry == null && ownerUnit != null && ownerUnit.IsAlive && q != null)
            {
                if (q.PullingPropId >= 0) { tetheredPropId = q.PullingPropId; pullingProp = true; }
                else if (q.HasActivePropTether) tetheredPropId = q.TetheredPropId;
            }

            bool daggerTether = targetEntry == null && tetheredPropId < 0 && ownerUnit != null && ownerUnit.IsAlive && q != null && q.HasActiveDaggerTether;
            if (targetEntry == null && tetheredPropId < 0 && !daggerTether)
            {
                hv.PendingTetherPulse = false;
                HideHeiQTetherWireRig(hv);
                return;
            }

            var w = HeiW.Of(ownerUnit);
            bool spinningTow = w != null && w.TowSpinActive;
            bool casterVisible = ownerEntry?.Transform != null && !ownerEntry.HiddenByFog && !ownerEntry.MeshHidden;
            bool airSpinOnly = w != null && w.TowSpinActive && !w.TowSpinFromGround;
            Transform hand = (hv.ShowCableThisFrame || (w != null && (w.IsAirborne || airSpinOnly)))
                ? (hv.LeftHandBone ?? hv.HandBone) : hv.HandBone;
            Vector3 startPos = casterVisible
                ? (hv.PoseRig != null && hv.PoseRig.QPullActiveThisFrame ? hv.PoseRig.QPullCableRearWorld
                    : (hand != null ? hand.position : ownerEntry.Transform.position + Vector3.up * 0.95f))
                : WorldScale.ToWorld(ownerUnit.Position) + Vector3.up * 0.95f;

            Vector3 propAnchor = default;
            if (targetEntry == null)
            {
                if (!TryResolveHeiQNonUnitAnchor(drawnWorld, ownerUnit, q, daggerTether, tetheredPropId, startPos, out var propSimPos, out propAnchor)
                    || (!casterVisible && !IsPointVisible(propSimPos)))
                {
                    HideHeiQTetherWireRig(hv);
                    return;
                }
            }

            if (hv.TetherRig == null) hv.TetherRig = CreateHeiTetherWireRig();
            var rig = hv.TetherRig;
            if (unitActive) rig.LastUnitTargetId = q.TetheredTargetId;
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);

            if (hv.PendingTetherPulse) { hv.PendingTetherPulse = false; rig.PulseAge = 0f; rig.TwangAge = 0f; }
            rig.PulseAge += wireDt;
            rig.TwangAge += wireDt;
            rig.Phase += wireDt;

            bool surging = rig.PulseAge < HeiTetherPulseDuration || pullTrailActive || spinningTow;
            if (targetEntry == null)
            {
                bool propTowed = !daggerTether && (pullingProp || (w != null && tetheredPropId >= 0 && w.TowPropId == tetheredPropId));
                UpdateHeiQTetherWireGeometry(rig, startPos, propAnchor,
                    shocking: spinningTow, surging: surging, towed: propTowed,
                    leashTension: propTowed ? 1f : 0.28f, isProp: true, Camera.main);
                return;
            }

            Vector3 targetChest = targetEntry.Transform.position + Vector3.up * HeiQTargetChestY;
            bool towed = pullTrailActive || (w != null && w.TowTargetId == targetEntry.CurrentUnit.Id);
            var tetherMod = HeiWireTetherModifier.Of(targetEntry.CurrentUnit, ownerUnit);
            bool shocking = spinningTow || (tetherMod != null && tetherMod.ShockTicksRemaining > 0);
            float simDist = System.Numerics.Vector2.Distance(ownerUnit.Position, targetEntry.CurrentUnit.Position);
            float leashTension = (pullTrailActive || spinningTow) ? 1f : (tetherMod != null && tetherMod.LeashRadius > 1e-3f
                ? Mathf.Clamp01((simDist - (tetherMod.LeashRadius - 110f)) / 110f) : 0f);
            UpdateHeiQTetherWireGeometry(rig, startPos, targetChest, shocking, surging, towed, leashTension, isProp: false, Camera.main);

            // Crisp brief electric-cyan Fresnel edge glint on the tethered target during shocks/surges/taut strain.
            if (targetEntry.Renderers != null && targetEntry.Renderers.Length > 0 && !targetEntry.HiddenByFog)
            {
                float rimAmt = surging ? (1f - Mathf.Clamp01(rig.PulseAge / HeiTetherPulseDuration)) * 0.72f
                    : shocking ? 0.42f
                    : leashTension > 0.45f ? (leashTension - 0.45f) * 0.55f : 0f;
                if (rimAmt > 0.04f)
                {
                    statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                    {
                        Renderers = targetEntry.Renderers,
                        Skip = targetEntry.Ring,
                        Fill = new Color(0.08f, 0.48f, 1.00f, rimAmt * 0.08f),
                        Rim = new Color(0.28f, 0.92f, 1.00f, rimAmt),
                        RimPower = 3.1f,
                    });
                }
            }
        }

        bool TryResolveHeiQPropAnchor(Simulation drawnWorld, Unit ownerUnit, HeiQ q, int propId, Vector3 startPos,
            out System.Numerics.Vector2 propSimPos, out Vector3 propAnchor)
        {
            propSimPos = default;
            propAnchor = default;
            if (drawnWorld == null || propId < 0) return false;

            bool hasSimPos = false;
            var projs = drawnWorld.Projectiles;
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.MapPropId != propId) continue;
                if (q.PullingPropProjectileId >= 0 && p.Id != q.PullingPropProjectileId) continue;
                bool ownProj = boundClient != null && IsLocalOwned(drawnWorld, ownerUnit, boundClient.OwnUnitId);
                propSimPos = SampleTrackedProjectileSimPos(p, drawnWorld, frameInterpT, ownProj, out _, out _);
                hasSimPos = true;
                break;
            }
            if (!hasSimPos && drawnWorld.TryGetMapPropInfo(propId, out _, out propSimPos, out _, out _))
                hasSimPos = true;
            if (!hasSimPos) return false;

            if (mapPropViews != null && mapPropViews.TryGetPropVisual(propId, out _, out var propBounds, out _, out _))
            {
                Vector3 toHei = startPos - propBounds.center;
                toHei.y = 0f;
                Vector3 towardHeiDir = toHei.sqrMagnitude > 1e-4f ? toHei.normalized : Vector3.forward;
                float nudge = Mathf.Min(propBounds.extents.x, propBounds.extents.z) * 0.65f;
                propAnchor = propBounds.center + towardHeiDir * nudge;
                return true;
            }

            propAnchor = WorldScale.ToWorld(propSimPos) + Vector3.up * 0.65f;
            return true;
        }

        static void UpdateHeiQTetherWireGeometry(
            HeiTetherWireRig rig, Vector3 startPos, Vector3 targetAnchor,
            bool shocking, bool surging, bool towed, float leashTension, bool isProp, Camera cam)
        {
            Vector3 flatToTarget = new Vector3(targetAnchor.x - startPos.x, 0f, targetAnchor.z - startPos.z);
            Vector3 flatDir = flatToTarget.sqrMagnitude > 1e-4f ? flatToTarget.normalized : Vector3.forward;
            Vector3 sideDir = Vector3.Cross(Vector3.up, flatDir).normalized;

            const float wrapRadius = 0.29f;
            Vector3 snareKnot = isProp ? targetAnchor : targetAnchor - flatDir * (wrapRadius + 0.02f);
            Vector3 seg = snareKnot - startPos;
            float dist = seg.magnitude;
            Vector3 dir = dist > 1e-4f ? seg / dist : flatDir;
            Vector3 perpA = Vector3.Cross(dir, Vector3.up);
            if (perpA.sqrMagnitude < 1e-4f) perpA = Vector3.right;
            else perpA.Normalize();

            // 1. Two crisscrossed 3D braided steel torso wrap coils tightly cinching unit targets (hidden on props).
            if (rig.SnareGoA != null && rig.SnareGoA.activeSelf == isProp) rig.SnareGoA.SetActive(!isProp);
            if (rig.SnareGoB != null && rig.SnareGoB.activeSelf == isProp) rig.SnareGoB.SetActive(!isProp);
            if (!isProp)
            {
                FillHeiSnareLoopTube(rig.SnareMeshA, rig.SnareSpineA, rig.SnareVertsA, rig.SnareNormsA,
                    targetAnchor, flatDir, sideDir, wrapRadius, 0.16f, 0.10f, 0.020f);
                FillHeiSnareLoopTube(rig.SnareMeshB, rig.SnareSpineB, rig.SnareVertsB, rig.SnareNormsB,
                    targetAnchor, flatDir, sideDir, wrapRadius * 0.97f, -0.15f, -0.12f, 0.019f);
            }

            if (rig.CinchClasp != null)
                rig.CinchClasp.SetPositionAndRotation(snareKnot, Quaternion.LookRotation(flatDir, Vector3.up));

            // 2. Main 3D dark braided steel tether from Hei's hand to the steel cinch clasp.
            float baseSag = Mathf.Min(0.24f, dist * 0.034f);
            float sag = towed ? Mathf.Min(0.015f, dist * 0.004f) : Mathf.Lerp(baseSag, Mathf.Min(0.02f, dist * 0.004f), leashTension);
            float twang = rig.TwangAge < 0.22f
                ? 0.048f * Mathf.Exp(-14f * rig.TwangAge) * Mathf.Sin(110f * rig.TwangAge) : 0f;
            float tensionBuzz = leashTension > 0.45f ? Mathf.Sin(rig.Phase * 92f) * 0.008f * leashTension : 0f;
            var spine = rig.Spine;
            int rows = spine.Length;
            for (int i = 0; i < rows; i++)
            {
                float f = (float)i / (rows - 1);
                float arch = 4f * f * (1f - f);
                float wave = Mathf.Sin(f * Mathf.PI * 2f) * twang + Mathf.Sin(f * Mathf.PI) * tensionBuzz;
                spine[i] = Vector3.Lerp(startPos, snareKnot, f) - Vector3.up * (sag * arch) + perpA * wave;
            }
            FillHeiSteelTubeMesh(rig.TubeMesh, spine, rig.Verts, rig.Normals, dir, perpA, 0.025f, 0.020f);

            // 3. Textured zap2x4 lightning surges racing along the steel cable (zero untextured LineRenderers!).
            Vector3 camPos = cam != null ? cam.transform.position : snareKnot + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            bool taut = towed || leashTension > 0.35f;

            if (rig.SurgeRibbonA != null && rig.SurgeRibbonB != null)
            {
                if (dist < 0.28f)
                {
                    rig.SurgeRibbonA.Renderer.enabled = false;
                    rig.SurgeRibbonB.Renderer.enabled = false;
                }
                else if (surging)
                {
                    float u = Mathf.Clamp01(rig.PulseAge / HeiTetherPulseDuration);
                    float head = Mathf.Clamp01(u * 1.55f);
                    float tail = Mathf.Clamp01(head - 0.56f);
                    float mid = (tail + head) * 0.5f;
                    float fade = (1f - u * u) * 2.35f;
                    int step = Mathf.FloorToInt(u * 9f);
                    Vector3 p0 = SampleSpine(spine, tail);
                    Vector3 p1 = SampleSpine(spine, mid);
                    Vector3 p2 = SampleSpine(spine, head);
                    PlaceElectricRibbon(rig.SurgeRibbonA, p0, p1, Mathf.Lerp(0.76f, 0.44f, u), camPos, pullTowardCam: 0.13f, lengthPad: 1.24f);
                    ApplyElectricBlock(rig.SurgeRibbonA, 2f, 4f, (step * 3) & 7, (step & 1) != 0, fade, HeiElecBoltOuter, HeiElecBoltCore);
                    PlaceElectricRibbon(rig.SurgeRibbonB, p1, p2, Mathf.Lerp(0.84f, 0.48f, u), camPos, pullTowardCam: 0.14f, lengthPad: 1.24f);
                    ApplyElectricBlock(rig.SurgeRibbonB, 2f, 4f, (step * 5 + 3) & 7, (step & 1) == 0, fade * 1.1f, HeiElecBoltOuter, HeiElecBoltCore);
                }
                else if (shocking || towed || taut)
                {
                    float strength = shocking ? 1.55f : towed ? 1.40f : Mathf.Lerp(0.80f, 1.55f, leashTension);
                    if (EvalElectricBurst(rig.Phase, 0.38f, 0f, 0.72f, 8, 19, out float bA, out int fA, out int cA, out bool flA))
                    {
                        float s0 = (cA & 1) == 0 ? 0.04f : 0.16f;
                        float s1 = (cA & 1) == 0 ? 0.58f : 0.70f;
                        PlaceElectricRibbon(rig.SurgeRibbonA, SampleSpine(spine, s0), SampleSpine(spine, s1), 0.52f, camPos, pullTowardCam: 0.12f, lengthPad: 1.20f);
                        ApplyElectricBlock(rig.SurgeRibbonA, 2f, 4f, fA, flA, bA * strength, HeiElecArcOuter, HeiElecArcCore);
                    }
                    else rig.SurgeRibbonA.Renderer.enabled = false;

                    if (EvalElectricBurst(rig.Phase, 0.44f, 0.42f, 0.68f, 8, 53, out float bB, out int fB, out int cB, out bool flB))
                    {
                        float s0 = (cB & 1) == 0 ? 0.44f : 0.32f;
                        PlaceElectricRibbon(rig.SurgeRibbonB, SampleSpine(spine, s0), SampleSpine(spine, 0.98f), 0.56f, camPos, pullTowardCam: 0.13f, lengthPad: 1.20f);
                        ApplyElectricBlock(rig.SurgeRibbonB, 2f, 4f, fB, flB, bB * strength, HeiElecArcOuter, HeiElecArcCore);
                    }
                    else rig.SurgeRibbonB.Renderer.enabled = false;
                }
                else
                {
                    // Clean intermittent micro-spark gliding down the dark steel cable while Q2 pull is armed.
                    float cycle = Mathf.Repeat(rig.Phase * 1.15f, 1f);
                    if (cycle < 0.46f)
                    {
                        float cu = cycle / 0.46f;
                        float s1 = Mathf.Clamp01(cu * 1.25f);
                        float s0 = Mathf.Clamp01(s1 - 0.34f);
                        int f = Mathf.FloorToInt(cu * 6f) & 7;
                        PlaceElectricRibbon(rig.SurgeRibbonA, SampleSpine(spine, s0), SampleSpine(spine, s1), 0.38f, camPos, pullTowardCam: 0.11f, lengthPad: 1.18f);
                        ApplyElectricBlock(rig.SurgeRibbonA, 2f, 4f, f, (f & 1) != 0, Mathf.Sin(cu * Mathf.PI) * 1.15f, HeiElecArcOuter, HeiElecArcCore);
                    }
                    else rig.SurgeRibbonA.Renderer.enabled = false;
                    rig.SurgeRibbonB.Renderer.enabled = false;
                }
            }

            // 4. Compact cinch-knot spark & torso crackle cards on the 3D steel coils.
            bool energizedKnot = surging || shocking || towed || leashTension > 0.40f;
            if (rig.KnotSpark != null)
            {
                if (surging || (energizedKnot && EvalElectricBurst(rig.Phase, 0.42f, 0.15f, 0.45f, 4, 71, out _, out _, out _, out _)))
                {
                    int tick = Mathf.FloorToInt(rig.Phase * 28f);
                    float knotInt = surging ? (1f - Mathf.Clamp01(rig.PulseAge / HeiTetherPulseDuration)) * 1.95f : 1.15f;
                    PlaceElectricCard(rig.KnotSpark, snareKnot, surging ? 0.72f : 0.52f, camPos, camRot, (tick * 83) % 360, pullTowardCam: 0.15f);
                    ApplyElectricBlock(rig.KnotSpark, 2f, 2f, tick & 3, false, knotInt, HeiElecBoltOuter, HeiElecBoltCore);
                }
                else rig.KnotSpark.Renderer.enabled = false;
            }
            if (isProp)
            {
                if (rig.TorsoCoronaA?.Renderer != null) rig.TorsoCoronaA.Renderer.enabled = false;
                if (rig.TorsoCoronaB?.Renderer != null) rig.TorsoCoronaB.Renderer.enabled = false;
            }
            else
            {
                UpdateHeiTetherTorsoCorona(rig.TorsoCoronaA, targetAnchor + sideDir * 0.22f + Vector3.up * 0.10f,
                    rig.Phase, 0.46f, 0.08f, energizedKnot, surging, camPos, camRot, 113);
                UpdateHeiTetherTorsoCorona(rig.TorsoCoronaB, targetAnchor - sideDir * 0.22f - Vector3.up * 0.08f,
                    rig.Phase, 0.54f, 0.51f, energizedKnot, surging, camPos, camRot, 167);
            }
        }

        static void UpdateHeiTetherTorsoCorona(ElectricQuadSlot slot, Vector3 pos, float phase, float period,
            float phaseOff, bool energized, bool surging, Vector3 camPos, Quaternion camRot, int seed)
        {
            if (slot == null) return;
            float duty = surging ? 0.90f : energized ? 0.62f : 0.24f;
            if (!EvalElectricBurst(phase, period, phaseOff, duty, 16, seed, out float b, out int f, out int cyc, out bool fl))
            {
                slot.Renderer.enabled = false;
                return;
            }
            float strength = surging ? 1.55f : energized ? 1.18f : 0.72f;
            PlaceElectricCard(slot, pos, surging ? 0.92f : 0.72f, camPos, camRot, (cyc * 97 + seed) % 360, pullTowardCam: 0.16f);
            ApplyElectricBlock(slot, 4f, 4f, f, fl, b * strength, HeiElecCoronaOuter, HeiElecCoronaCore);
        }

        static Vector3 SampleSpine(Vector3[] spine, float t)
        {
            int last = spine.Length - 1;
            float sf = Mathf.Clamp01(t) * last;
            int idx = Mathf.Clamp(Mathf.FloorToInt(sf), 0, last - 1);
            return Vector3.Lerp(spine[idx], spine[idx + 1], sf - idx);
        }

        static void FillHeiSnareLoopTube(
            Mesh tubeMesh, Vector3[] spine, Vector3[] verts, Vector3[] norms,
            Vector3 chest, Vector3 flatDir, Vector3 sideDir, float radius, float tiltSide, float tiltBack, float tubeRadius)
        {
            int segs = spine.Length - 1;
            for (int i = 0; i <= segs; i++)
            {
                float ang = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                float yOff = s * tiltSide + (c + 1f) * 0.5f * tiltBack;
                spine[i] = chest + flatDir * (c * radius) + sideDir * (s * radius) + Vector3.up * yOff;
            }
            FillHeiSteelTubeMesh(tubeMesh, spine, verts, norms, sideDir, Vector3.up, tubeRadius, tubeRadius);
        }

        void SpawnHeiQElectricSnap(Vector3 centerWorld, float scale = 1.0f, float duration = 0.24f, bool steelRicochet = false)
        {
            if (!EnsureHeiComboElectricAssets()) return;
            HeiQElectricSnapFx fx = null;
            for (int i = 0; i < heiQElectricSnaps.Count; i++)
            {
                if (!heiQElectricSnaps[i].Active && heiQElectricSnaps[i].Root != null)
                {
                    fx = heiQElectricSnaps[i];
                    break;
                }
            }
            if (fx == null)
            {
                var root = new GameObject($"HeiQElectricSnap_{heiQElectricSnaps.Count}");
                root.transform.SetParent(transform, false);
                fx = new HeiQElectricSnapFx
                {
                    Root = root,
                    CoronaA = CreateElectricQuadSlot(root.transform, "SnapCoronaA", heiElectricCoronaMat),
                    CoronaB = CreateElectricQuadSlot(root.transform, "SnapCoronaB", heiElectricCoronaMat),
                    StarCore = CreateElectricQuadSlot(root.transform, "SnapStarCore", heiElectricSparkMat),
                    ForkA = CreateElectricQuadSlot(root.transform, "SnapForkA", heiElectricBoltMat),
                    ForkB = CreateElectricQuadSlot(root.transform, "SnapForkB", heiElectricBoltMat),
                };
                heiQElectricSnaps.Add(fx);
            }

            int seed = ++heiQSnapSeed * 43 + 11;
            float a1 = HashSigned(seed) * Mathf.PI;
            float a2 = a1 + Mathf.PI * 0.72f + HashSigned(seed + 7) * 0.45f;
            fx.Center = centerWorld;
            fx.ForkDirA = new Vector3(Mathf.Cos(a1), 0.25f + 0.35f * Mathf.Abs(HashSigned(seed + 13)), Mathf.Sin(a1)).normalized;
            fx.ForkDirB = new Vector3(Mathf.Cos(a2), -0.15f + 0.35f * HashSigned(seed + 19), Mathf.Sin(a2)).normalized;
            fx.Scale = scale;
            fx.Elapsed = 0f;
            fx.Duration = duration;
            fx.Seed = seed;
            fx.SteelTint = steelRicochet;
            fx.Active = true;
            if (!fx.Root.activeSelf) fx.Root.SetActive(true);
            WriteHeiQElectricSnap(fx, 0f, Camera.main);
        }

        void StepHeiQFx(bool worldPaused)
        {
            if (heiQElectricSnaps.Count == 0) return;
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            var cam = Camera.main;
            for (int i = 0; i < heiQElectricSnaps.Count; i++)
            {
                var fx = heiQElectricSnaps[i];
                if (!fx.Active) continue;
                fx.Elapsed += dt;
                if (fx.Elapsed >= fx.Duration || fx.Root == null)
                {
                    fx.Active = false;
                    if (fx.Root != null && fx.Root.activeSelf) fx.Root.SetActive(false);
                    continue;
                }
                WriteHeiQElectricSnap(fx, Mathf.Clamp01(fx.Elapsed / fx.Duration), cam);
            }
        }

        static void WriteHeiQElectricSnap(HeiQElectricSnapFx fx, float u, Camera cam)
        {
            Vector3 camPos = cam != null ? cam.transform.position : fx.Center + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            float fade = Mathf.Pow(1f - u, 1.25f);
            float expand = Mathf.Lerp(0.72f, 1.18f, 1f - (1f - u) * (1f - u)) * fx.Scale;
            int step = Mathf.FloorToInt(u * 7.5f);
            Color outer = fx.SteelTint ? HeiQSteelRicochetOuter : HeiElecBoltOuter;
            Color core = fx.SteelTint ? HeiQSteelRicochetCore : HeiElecBoltCore;

            PlaceElectricCard(fx.CoronaA, fx.Center, 1.52f * expand, camPos, camRot, (fx.Seed * 37 + step * 53) % 360, pullTowardCam: 0.18f);
            ApplyElectricBlock(fx.CoronaA, 4f, 4f, (fx.Seed + step * 3) & 15, (step & 1) != 0, fade * 2.15f, outer, core);

            PlaceElectricCard(fx.CoronaB, fx.Center + Vector3.up * 0.08f, 1.18f * expand, camPos, camRot, (fx.Seed * 71 + step * 89 + 90) % 360, pullTowardCam: 0.20f);
            ApplyElectricBlock(fx.CoronaB, 4f, 4f, (fx.Seed * 3 + step * 5 + 7) & 15, (step & 1) == 0, fade * 1.75f, outer, core);

            float starFade = Mathf.Clamp01(1f - u * 1.65f);
            if (starFade > 0.02f)
            {
                PlaceElectricCard(fx.StarCore, fx.Center, 1.24f * expand, camPos, camRot, (fx.Seed * 19 + step * 67) % 360, pullTowardCam: 0.22f);
                ApplyElectricBlock(fx.StarCore, 2f, 2f, (fx.Seed + step) & 3, false, starFade * 2.55f, outer, core);
            }
            else fx.StarCore.Renderer.enabled = false;

            float forkLen = 1.42f * expand;
            PlaceElectricRibbon(fx.ForkA, fx.Center - fx.ForkDirA * (forkLen * 0.20f), fx.Center + fx.ForkDirA * forkLen,
                Mathf.Lerp(0.76f, 0.38f, u) * fx.Scale, camPos, pullTowardCam: 0.19f, lengthPad: 1.22f);
            ApplyElectricBlock(fx.ForkA, 2f, 4f, (fx.Seed + step * 3) & 7, (step & 1) != 0, fade * 2.25f, outer, core);

            PlaceElectricRibbon(fx.ForkB, fx.Center - fx.ForkDirB * (forkLen * 0.15f), fx.Center + fx.ForkDirB * (forkLen * 0.88f),
                Mathf.Lerp(0.64f, 0.32f, u) * fx.Scale, camPos, pullTowardCam: 0.19f, lengthPad: 1.22f);
            ApplyElectricBlock(fx.ForkB, 2f, 4f, (fx.Seed * 5 + step * 5 + 3) & 7, (step & 1) == 0, fade * 1.85f, outer, core);
        }

        Vector3 ResolveHeiQTargetGround(Unit ownerUnit, System.Numerics.Vector2 simPos)
        {
            Vector3 fallback = WorldScale.ToWorld(simPos);
            var q = HeiQ.Of(ownerUnit);
            if (q != null && q.TetheredTargetId >= 0)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var cand = entries[i];
                    if (cand.CurrentUnit != null && cand.CurrentUnit.Id == q.TetheredTargetId && cand.Transform != null)
                    {
                        Vector3 p = cand.Transform.position;
                        float dx = p.x - fallback.x, dz = p.z - fallback.z;
                        if (dx * dx + dz * dz <= 6.25f) return p;
                        break;
                    }
                }
            }
            return fallback;
        }

        void SpawnHeiQUnitHitFx(Unit unit, Vector3 targetGround)
        {
            Vector3 chest = targetGround + Vector3.up * HeiQTargetChestY;
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            // 1) Razor-sharp Misaka anime lightning jolt across the target torso.
            var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.30f, chest, randYaw, destroyImmediate: true);
            if (jolt != null) { jolt.SetUniformScale(1.05f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.35f); }

            // 2) Crisp radial high-voltage shockwave under the victim's feet.
            var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.26f, targetGround + Vector3.up * 0.08f, randYaw, destroyImmediate: true);
            if (ring != null) { ring.SetUniformScale(0.34f); ring.BindClock(unit.Id, 1.85f); ring.Mdx?.Step(0.06f); }

            // 3) Layered FoW-masked textured anime lightning burst (replaces invisible flower dots & ugly LineRenderer cage).
            SpawnHeiQElectricSnap(chest, scale: 1.05f, duration: 0.28f);
        }

        void SpawnHeiQTerrainHitFx(Unit unit, Vector3 hitPos)
        {
            const float burstScale = 0.42f;
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.22f,
                hitPos - Vector3.up * (HeiQHitBurstNativeY * burstScale), randYaw, destroyImmediate: true);
            if (burst != null) { burst.SetUniformScale(burstScale); burst.BindClock(unit.Id, 1.60f); burst.Mdx?.Step(0.07f); }
            SpawnHeiQElectricSnap(hitPos, scale: 0.58f, duration: 0.18f, steelRicochet: true);
        }

        void SpawnHeiQShockTickFx(Unit unit, Vector3 targetGround)
        {
            Vector3 chest = targetGround + Vector3.up * HeiQTargetChestY;
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.28f, chest, randYaw, destroyImmediate: true);
            if (jolt != null) { jolt.SetUniformScale(0.95f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.30f); }

            SpawnHeiQElectricSnap(chest, scale: 0.90f, duration: 0.22f);
        }

        void SpawnHeiQPullFx(Unit unit, Vector3 pullGround)
        {
            Vector3 chest = pullGround + Vector3.up * HeiQTargetChestY;
            Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.28f, chest, randYaw, destroyImmediate: true);
            if (jolt != null) { jolt.SetUniformScale(1.02f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.40f); }

            var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.24f, pullGround + Vector3.up * 0.08f, randYaw, destroyImmediate: true);
            if (ring != null) { ring.SetUniformScale(0.32f); ring.BindClock(unit.Id, 1.95f); ring.Mdx?.Step(0.06f); }

            SpawnHeiQElectricSnap(chest, scale: 1.05f, duration: 0.26f);
        }

        void HandleHeiQCue(HeiLoadoutView hv, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.SecondaryId == HeiQ.CueHitUnit || ev.SecondaryId == HeiQ.CueHitTerrain)
            {
                bool posVis = IsPointVisible(ev.Position);
                Vector3 hitW = ev.SecondaryId == HeiQ.CueHitUnit
                    ? ResolveHeiQTargetGround(unit, ev.Position)
                    : WorldScale.ToWorld(ev.Position) + Vector3.up * 0.90f;
                if (posVis)
                {
                    if (ev.SecondaryId == HeiQ.CueHitUnit)
                    {
                        hv.PendingTetherPulse = true;
                        SpawnHeiQUnitHitFx(unit, hitW);
                    }
                    else
                    {
                        SpawnHeiQTerrainHitFx(unit, hitW);
                    }
                }
                if (ev.SecondaryId == HeiQ.CueHitUnit)
                {
                    PlayHeiCueSfx(e, hv, unit, hidden, hitW, HeiSfxChannel.BladePlant, "Vespa/vespa_r_hit", 0.68f, allowPositionalWhenHidden: posVis);
                    PlayHeiCueSfx(e, hv, unit, hidden, hitW, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_d_mark", 0.62f, allowPositionalWhenHidden: posVis);
                }
                else
                {
                    PlayHeiCueSfxVariant(e, hv, unit, hidden, hitW, HeiSfxChannel.BladePlant, PickHeiMetalClackClip, 0.48f, allowPositionalWhenHidden: posVis);
                }
            }
            else if (ev.SecondaryId == HeiQ.CueShockTick)
            {
                hv.PendingTetherPulse = true;
                bool posVis = IsPointVisible(ev.Position);
                Vector3 hitW = ResolveHeiQTargetGround(unit, ev.Position);
                if (posVis)
                    SpawnHeiQShockTickFx(unit, hitW);
                PlayHeiCueSfxVariant(e, hv, unit, hidden, hitW, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.48f, allowPositionalWhenHidden: posVis);
            }
            else if (ev.SecondaryId == HeiQ.CuePull)
            {
                hv.PendingTetherPulse = true;
                var wPull = HeiW.Of(unit);
                if (hv.TetherRig != null && hv.TetherRig.LastUnitTargetId >= 0 && wPull?.TowSpinActive != true)
                {
                    hv.TetherRig.PullTrailTargetId = hv.TetherRig.LastUnitTargetId;
                    hv.TetherRig.PullTrailRemaining = 0.26f;
                }
                if (wPull?.TowSpinActive != true)
                    TriggerHeiQPullAnim(e, hv);
                if (!hidden && e?.Transform != null)
                    SpawnHeiDustPuff(e.Transform.position, -e.Transform.forward, isTakeoff: true);
                bool posVis = IsPointVisible(ev.Position);
                Vector3 pullGround = ResolveHeiQTargetGround(unit, ev.Position);
                if (posVis)
                {
                    SpawnHeiDustPuff(pullGround, new Vector3(unit.Facing.X, 0f, unit.Facing.Y), isTakeoff: true);
                    SpawnHeiQPullFx(unit, pullGround);
                }
                PlayHeiCueSfx(e, hv, unit, hidden, pullGround, HeiSfxChannel.CableMotion, "Vespa/vespa_r_recall", 0.66f, allowPositionalWhenHidden: posVis);
                if (own && !hidden) FollowCamera.Shake(2.0f, 0.08f);
            }
            else if (ev.SecondaryId == HeiQ.CueWebRip)
            {
                HandleHeiQWebRipCue(hv, e, unit, in ev, hidden);
            }
            else if (ev.SecondaryId == HeiQ.CueHitProp)
            {
                hv.PendingTetherPulse = true;
                bool posVisible = IsPointVisible(ev.Position);
                Vector3 hitPos = WorldScale.ToWorld(ev.Position);
                if (posVisible)
                {
                    Vector3 sparkPos = hitPos + Vector3.up * 0.75f;
                    SpawnHeiQElectricSnap(sparkPos, scale: 1.05f, duration: 0.24f, steelRicochet: true);
                    const float burstScale = 0.50f;
                    var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.24f,
                        sparkPos - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
                    if (burst != null) { burst.SetUniformScale(burstScale); burst.BindClock(unit.Id, 1.55f); burst.Mdx?.Step(0.06f); }
                }
                PlayHeiCueSfx(e, hv, unit, hidden, hitPos, HeiSfxChannel.BladePlant, "Billy/Knives/knife_backstab_metal", 0.58f, allowPositionalWhenHidden: posVisible);
                PlayHeiCueSfxVariant(e, hv, unit, hidden, hitPos, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.42f, allowPositionalWhenHidden: posVisible);
            }
            else if (ev.SecondaryId == HeiQ.CuePropPull)
            {
                hv.PendingTetherPulse = true;
                if (HeiW.Of(unit)?.TowSpinActive != true)
                    TriggerHeiQPullAnim(e, hv);
                if (!hidden && e?.Transform != null)
                    SpawnHeiDustPuff(e.Transform.position, -e.Transform.forward, isTakeoff: true);
                bool posVisible = IsPointVisible(ev.Position);
                Vector3 pullPos = WorldScale.ToWorld(ev.Position);
                if (posVisible)
                {
                    SpawnHeiQElectricSnap(pullPos + Vector3.up * 0.72f, scale: 1.15f, duration: 0.24f);
                    SpawnHeiDustPuff(pullPos, new Vector3(unit.Facing.X, 0f, unit.Facing.Y), isTakeoff: true);
                }
                PlayHeiCueSfx(e, hv, unit, hidden, pullPos, HeiSfxChannel.CableMotion, "Vespa/vespa_r_recall", 0.60f, allowPositionalWhenHidden: posVisible);
                if (own && !hidden) FollowCamera.Shake(1.7f, 0.08f);
            }
            else if (ev.SecondaryId == HeiQ.CuePropImpact)
            {
                bool posVisible = IsPointVisible(ev.Position);
                Vector3 ground = WorldScale.ToWorld(ev.Position);
                Vector3 chest = ground + Vector3.up * 0.96f;
                if (posVisible)
                {
                    Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    SpawnHeiQElectricSnap(chest, scale: 1.25f, duration: 0.28f);
                    var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.34f, chest, randYaw, destroyImmediate: true);
                    if (jolt != null) { jolt.SetUniformScale(1.14f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.35f); }
                    var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.30f, ground + Vector3.up * 0.08f, randYaw, destroyImmediate: true);
                    if (ring != null) { ring.SetUniformScale(0.46f); ring.BindClock(unit.Id, 1.65f); ring.Mdx?.Step(0.05f); }
                }
                if (posVisible)
                {
                    PlayHeiPosSfx(hv, unit, chest, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_slam_r", 0.70f);
                    PlayHeiPosSfx(hv, unit, chest, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_e_drop", 0.50f);
                }
                else if (!hidden)
                {
                    PlayHeiCueSfx(e, hv, unit, hidden: false, chest, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_slam_r", 0.70f);
                    PlayHeiCueSfx(e, hv, unit, hidden: false, chest, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_e_drop", 0.50f);
                }
                if (own) FollowCamera.Shake(2.4f, 0.10f);
            }
            else if (ev.SecondaryId == HeiQ.CueDaggerAirLaunch)
                HandleHeiQDaggerLaunchCue(e, unit, in ev, own, hidden);
        }

        void HandleHeiQWebRipCue(HeiLoadoutView hv, Entry e, Unit unit, in SimEvent ev, bool hidden)
        {
            bool posVisible = IsPointVisible(ev.Position);
            if (posVisible)
            {
                Vector3 ripGround = ResolveHeiQTargetGround(unit, ev.Position);
                Vector3 ripChest = ripGround + Vector3.up * HeiQTargetChestY;
                Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.30f, ripChest, randYaw, destroyImmediate: true);
                if (jolt != null) { jolt.SetUniformScale(1.12f); jolt.SetHueShift(0.38f); jolt.BindClock(unit.Id, 1.40f); }

                var ring = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.26f, ripGround + Vector3.up * 0.08f, randYaw, destroyImmediate: true);
                if (ring != null) { ring.SetUniformScale(0.38f); ring.BindClock(unit.Id, 1.85f); ring.Mdx?.Step(0.06f); }

                SpawnHeiQElectricSnap(ripChest, scale: 1.25f, duration: 0.28f);
            }
            PlayHeiCueSfx(e, hv, unit, hidden, WorldScale.ToWorld(ev.Position), HeiSfxChannel.WebCue, "Vespa/vespa_r_rip", 0.62f, allowPositionalWhenHidden: posVisible);
        }
    }
}
