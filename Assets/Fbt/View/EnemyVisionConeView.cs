using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Draws translucent crimson security-camera / sensor-style forward ground vision cones for enemy units
    /// with an active directional <see cref="VisionProfile"/> (e.g. Li Shuwen charging Q).
    /// Only the forward directional sector is shown (no rear circle around the caster), masked against
    /// the local team's Fog of War in <c>Fbt/VisionCone</c>.
    /// </summary>
    internal static class EnemyVisionConeView
    {
        const int AngularSegments = 48;
        const int RadialRings = 12;
        const int VertsPerRing = AngularSegments + 1;
        const int VertexCount = VertsPerRing * (RadialRings + 1);
        const int IndexCount = AngularSegments * RadialRings * 6;
        const float GroundHoverMeters = 0.06f;
        const float GeomEps = 1e-3f;

        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdAlert = Shader.PropertyToID("_Alert");
        static readonly int IdCharge = Shader.PropertyToID("_Charge");
        static readonly Color SensorRed = new Color(1.00f, 0.13f, 0.10f, 1.0f);

        sealed class ConeSlot
        {
            public GameObject Go;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public MaterialPropertyBlock Props;
            public Vector3[] Vertices;
            public Vector2[] Uv1;
            public bool HasCachedGeom;
            public MapNavGrid LastNav;
            public float LastPosX;
            public float LastPosY;
            public float LastFacingX;
            public float LastFacingY;
            public float LastRadius;
            public float LastHalfAngle;
            public float LastForwardRadius;
            public float LastUv1ForwardRadius;
            public bool HasCachedProps;
            public float LastAlert;
            public float LastCharge;
        }

        static readonly List<ConeSlot> slots = new List<ConeSlot>(2);
        static Material sharedMat;
        static int[] sharedIndices;
        static Vector2[] sharedUv0;
        static bool reloadHooked;

        internal static bool ShouldShowConeFor(Simulation world, Unit u, Unit drawnUnit, int ownTeam)
        {
            if (world == null || u == null || !u.IsAlive || u.IsHiddenFromMap || u.Team == ownTeam || world.HasLenStealth(u))
                return false;
            if ((u.IsInvisible && !world.HasTrueSight(u, ownTeam)) || world.IsCamouflagedFrom(u, ownTeam))
                return false;
            if (drawnUnit == null || !drawnUnit.IsAlive || drawnUnit.IsHiddenFromMap)
                return false;
            if ((drawnUnit.IsInvisible && !world.HasTrueSight(drawnUnit, ownTeam)) || world.IsCamouflagedFrom(drawnUnit, ownTeam))
                return false;
            return true;
        }

        internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active)
        {
            if (!active || world == null || ownUnit == null)
            {
                HideAll();
                return;
            }

            int used = 0;
            var units = world.Units;
            int ownTeam = ownUnit.Team;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.IsHiddenFromMap || u.Team == ownTeam || world.HasLenStealth(u)) continue;

                var drawnUnit = views != null ? views.ResolveDrawnUnit(u.Id) ?? u : u;
                if (!ShouldShowConeFor(world, u, drawnUnit, ownTeam)) continue;

                var vision = world.GetUnitVision(drawnUnit);
                if (!vision.IsDirectional || vision.HideEnemyCone) continue;

                var originSim = views != null && views.TryGetDrawnSimPosition(u.Id, out var drawnPos)
                    ? drawnPos
                    : drawnUnit.Position;
                if (!float.IsFinite(originSim.X) || !float.IsFinite(originSim.Y)) continue;

                var slot = EnsureSlot(used++);
                if (slot == null) continue;

                float effectiveCos = Mathf.Clamp((vision.CosInner + vision.CosOuter) * 0.5f, -0.99f, 0.999f);
                bool alert = IsInForwardSector(originSim, vision, effectiveCos, ownUnit);
                float charge = Mathf.Clamp01((vision.ForwardRadius - vision.Radius) / 360f);
                RebuildSlotMesh(slot, world.Nav, originSim, vision, effectiveCos, alert ? 1f : 0f, charge);
                if (!slot.Go.activeSelf) slot.Go.SetActive(true);
            }

            for (int i = used; i < slots.Count; i++)
                if (slots[i].Go != null && slots[i].Go.activeSelf)
                    slots[i].Go.SetActive(false);
        }

        static bool IsInForwardSector(System.Numerics.Vector2 originSim, in VisionProfile vision, float sectorCos, Unit target)
        {
            if (target == null || !target.IsAlive) return false;
            var delta = target.Position - originSim;
            float distSq = delta.LengthSquared();
            if (distSq <= 1e-4f || distSq > vision.ForwardRadius * vision.ForwardRadius) return false;
            float cosA = (delta.X * vision.ForwardDir.X + delta.Y * vision.ForwardDir.Y) / Mathf.Sqrt(distSq);
            return cosA >= sectorCos;
        }

        internal static void HideAll()
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Go != null && slots[i].Go.activeSelf)
                    slots[i].Go.SetActive(false);
        }

        internal static void Dispose()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                DestroyRuntime(s.Mesh);
                DestroyRuntime(s.Go);
            }
            slots.Clear();
            DestroyRuntime(sharedMat);
            sharedMat = null;
        }

        static ConeSlot EnsureSlot(int index)
        {
            if (index < slots.Count && slots[index].Go != null && slots[index].Mesh != null)
                return slots[index];

            if (sharedMat == null)
            {
                var shader = Resources.Load<Shader>("VisionCone") ?? Shader.Find("Fbt/VisionCone");
                if (shader == null) return null;
                sharedMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
#if UNITY_EDITOR
                if (!reloadHooked)
                {
                    reloadHooked = true;
                    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
                }
#endif
            }

            if (sharedIndices == null)
            {
                sharedIndices = new int[IndexCount];
                int k = 0;
                for (int r = 0; r < RadialRings; r++)
                {
                    int row0 = r * VertsPerRing;
                    int row1 = (r + 1) * VertsPerRing;
                    for (int a = 0; a < AngularSegments; a++)
                    {
                        int v00 = row0 + a;
                        int v01 = row0 + a + 1;
                        int v10 = row1 + a;
                        int v11 = row1 + a + 1;
                        sharedIndices[k++] = v00;
                        sharedIndices[k++] = v10;
                        sharedIndices[k++] = v11;
                        sharedIndices[k++] = v00;
                        sharedIndices[k++] = v11;
                        sharedIndices[k++] = v01;
                    }
                }
            }

            if (sharedUv0 == null)
            {
                sharedUv0 = new Vector2[VertexCount];
                for (int a = 0; a <= AngularSegments; a++)
                {
                    float signedAng = (a / (float)AngularSegments) * 2f - 1f;
                    for (int r = 0; r <= RadialRings; r++)
                    {
                        float frac = r / (float)RadialRings;
                        sharedUv0[r * VertsPerRing + a] = new Vector2(frac, signedAng);
                    }
                }
            }

            var go = new GameObject("EnemyVisionCone") { hideFlags = HideFlags.HideAndDontSave };
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var mesh = new Mesh { name = "EnemyVisionConeMesh", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            var verts = new Vector3[VertexCount];
            var uv1 = new Vector2[VertexCount];
            mesh.SetVertices(verts);
            mesh.SetUVs(0, sharedUv0);
            mesh.SetUVs(1, uv1);
            mesh.SetIndices(sharedIndices, MeshTopology.Triangles, 0, calculateBounds: false);
            mf.sharedMesh = mesh;

            var slot = new ConeSlot
            {
                Go = go,
                Filter = mf,
                Renderer = mr,
                Mesh = mesh,
                Props = new MaterialPropertyBlock(),
                Vertices = verts,
                Uv1 = uv1,
            };
            if (index < slots.Count) slots[index] = slot;
            else slots.Add(slot);
            return slot;
        }

        static void RebuildSlotMesh(ConeSlot slot, MapNavGrid nav, System.Numerics.Vector2 originSim, in VisionProfile vision,
            float sectorCos, float alert, float charge)
        {
            float halfAngle = Mathf.Acos(sectorCos);
            bool geomDirty = !slot.HasCachedGeom
                || slot.LastNav != nav
                || Mathf.Abs(originSim.X - slot.LastPosX) > GeomEps
                || Mathf.Abs(originSim.Y - slot.LastPosY) > GeomEps
                || Mathf.Abs(vision.ForwardDir.X - slot.LastFacingX) > GeomEps
                || Mathf.Abs(vision.ForwardDir.Y - slot.LastFacingY) > GeomEps
                || Mathf.Abs(vision.Radius - slot.LastRadius) > GeomEps
                || Mathf.Abs(halfAngle - slot.LastHalfAngle) > GeomEps
                || Mathf.Abs(vision.ForwardRadius - slot.LastForwardRadius) > GeomEps;

            if (geomDirty)
            {
                bool uv1Dirty = !slot.HasCachedGeom || Mathf.Abs(vision.ForwardRadius - slot.LastUv1ForwardRadius) > GeomEps;
                float baseAngle = Mathf.Atan2(vision.ForwardDir.Y, vision.ForwardDir.X);
                float forwardRadiusM = vision.ForwardRadius * WorldScale.MetersPerUnit;
                float originX = originSim.X * WorldScale.MetersPerUnit;
                float originZ = originSim.Y * WorldScale.MetersPerUnit;
                float originY = WorldScale.GroundY(originX, originZ) + GroundHoverMeters;

                var verts = slot.Vertices;
                var uv1 = slot.Uv1;

                for (int a = 0; a <= AngularSegments; a++)
                {
                    float signedAng = (a / (float)AngularSegments) * 2f - 1f; // [-1..1]
                    float worldAngle = baseAngle + signedAng * halfAngle;
                    float dx = Mathf.Cos(worldAngle);
                    float dy = Mathf.Sin(worldAngle);

                    for (int r = 0; r <= RadialRings; r++)
                    {
                        float frac = r / (float)RadialRings;
                        float distM = forwardRadiusM * frac;
                        float wx = originX + dx * distM;
                        float wz = originZ + dy * distM;
                        float wy = r == 0 ? originY : WorldScale.GroundY(wx, wz) + GroundHoverMeters;
                        int idx = r * VertsPerRing + a;
                        verts[idx] = new Vector3(wx, wy, wz);
                        if (uv1Dirty)
                            uv1[idx] = new Vector2(distM, 0f);
                    }
                }

                slot.Mesh.SetVertices(verts);
                if (uv1Dirty)
                {
                    slot.Mesh.SetUVs(1, uv1);
                    slot.LastUv1ForwardRadius = vision.ForwardRadius;
                }
                float boundExtent = forwardRadiusM * 2f + 2f;
                slot.Mesh.bounds = new Bounds(new Vector3(originX, originY, originZ), new Vector3(boundExtent, 40f, boundExtent));

                slot.HasCachedGeom = true;
                slot.LastNav = nav;
                slot.LastPosX = originSim.X;
                slot.LastPosY = originSim.Y;
                slot.LastFacingX = vision.ForwardDir.X;
                slot.LastFacingY = vision.ForwardDir.Y;
                slot.LastRadius = vision.Radius;
                slot.LastHalfAngle = halfAngle;
                slot.LastForwardRadius = vision.ForwardRadius;
            }

            if (!slot.HasCachedProps || Mathf.Abs(alert - slot.LastAlert) > 1e-4f || Mathf.Abs(charge - slot.LastCharge) > 1e-4f)
            {
                slot.Props.Clear();
                slot.Props.SetColor(IdBaseColor, SensorRed);
                slot.Props.SetFloat(IdAlert, alert);
                slot.Props.SetFloat(IdCharge, charge);
                slot.Renderer.SetPropertyBlock(slot.Props);
                slot.HasCachedProps = true;
                slot.LastAlert = alert;
                slot.LastCharge = charge;
            }
        }

        static void DestroyRuntime(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
