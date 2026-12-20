using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.View
{
    /// <summary>
    /// A viewer-only second draw of a character. Mirror the transforms needed by the renderers
    /// without instantiating the prefab, its behaviours, hit targets, audio or animation events.
    /// </summary>
    internal sealed class CharacterDouble
    {
        readonly Transform root;
        readonly Dictionary<Transform, Transform> bones = new Dictionary<Transform, Transform>();
        readonly Renderer ring;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly List<Material> materials = new List<Material>();

        static readonly float[] CandidateAngleOffsets =
        {
            0f,
            Mathf.PI * 0.5f,
            -Mathf.PI * 0.5f,
            Mathf.PI,
            Mathf.PI * 0.25f,
            -Mathf.PI * 0.25f,
            Mathf.PI * 0.75f,
            -Mathf.PI * 0.75f,
        };
        static readonly float[] PullbackScales = { 0.75f, 0.5f, 0.25f };
        const float DefaultOffsetMeters = 1.65f;
        const float DefaultOffsetSim = DefaultOffsetMeters / WorldScale.MetersPerUnit;

        internal readonly Renderer[] Renderers;
        internal Renderer Ring => ring;
        internal Vector3 Offset { get; private set; }
        internal bool Visible => root != null && root.gameObject.activeSelf;

        internal CharacterDouble(UnitViews.Entry e)
        {
            root = new GameObject("Character double").transform;
            root.SetParent(e.Transform.parent, false);
            bones.Add(e.Transform, root);
            Renderers = new Renderer[e.Renderers.Length];
            for (int i = 0; i < Renderers.Length; i++)
                Renderers[i] = MirrorRenderer(e.Renderers[i]);
            ring = MirrorRenderer(e.Ring);
        }

        Transform Mirror(Transform source)
        {
            if (source == null) return null;
            if (bones.TryGetValue(source, out var copy)) return copy;
            var parent = Mirror(source.parent);
            if (parent == null) return null; // Never mirror a rig outside the character hierarchy.
            copy = new GameObject(source.name).transform;
            copy.SetParent(parent, false);
            bones.Add(source, copy);
            return copy;
        }

        Renderer MirrorRenderer(Renderer source)
        {
            if (source == null) return null;
            var node = Mirror(source.transform);
            if (node == null) return null;
            var go = node.gameObject;
            go.layer = source.gameObject.layer;
            if (source is SkinnedMeshRenderer skin)
            {
                var copy = go.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = skin.sharedMesh;
                var joints = skin.bones;
                for (int i = 0; i < joints.Length; i++)
                    joints[i] = Mirror(joints[i]);
                copy.bones = joints;
                copy.rootBone = Mirror(skin.rootBone);
                copy.localBounds = skin.localBounds;
                copy.quality = skin.quality;
                return copy;
            }
            if (source is MeshRenderer && source.TryGetComponent(out MeshFilter mesh))
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                return go.AddComponent<MeshRenderer>();
            }
            return null;
        }

        internal static Vector3 Displacement(Vector3 ground, int seed, int unitId, MapNavGrid nav = null, Vec2? simOrigin = null)
        {
            float baseAngle = Mathf.Repeat((seed & 65535) / 65536f + unitId * 0.381966f, 1f) * 2f * Mathf.PI;
            if (nav == null || !nav.IsLoaded)
            {
                var delta = new Vector3(Mathf.Cos(baseAngle), 0f, Mathf.Sin(baseAngle)) * DefaultOffsetMeters;
                delta.y = WorldScale.GroundY(ground.x + delta.x, ground.z + delta.z) - ground.y;
                return delta;
            }

            var origin = simOrigin ?? WorldScale.ToSim(ground);
            byte originZone = nav.ZoneId(origin.X, origin.Y);
            ushort originComp = nav.ComponentId(origin.X, origin.Y);
            float originHeight = nav.GroundHeight(origin.X, origin.Y);

            Vec2 preferredCand = origin + new Vec2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle)) * DefaultOffsetSim;
            Vec2 bestFree = origin;
            float bestDistSq = -1f;

            for (int i = 0; i < CandidateAngleOffsets.Length; i++)
            {
                float a = baseAngle + CandidateAngleOffsets[i];
                var cand = origin + new Vec2(Mathf.Cos(a), Mathf.Sin(a)) * DefaultOffsetSim;
                if (nav.TraceSegment(origin, cand, out var lastFree))
                {
                    if (IsCleanWalkable(nav, cand, originZone, originComp))
                        return SimTargetToWorldDelta(ground, cand);
                }
                else if (IsCleanWalkable(nav, lastFree, originZone, originComp))
                {
                    float distSq = Vec2.DistanceSquared(origin, lastFree);
                    if (distSq > bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestFree = lastFree;
                    }
                }
            }

            if (bestDistSq >= 400f)
                return SimTargetToWorldDelta(ground, bestFree);

            // Fallback when origin sits on a non-walkable edge where TraceSegment stops immediately:
            // try pulled-back walkable samples along the candidate directions at matching elevation.
            for (int s = 0; s < PullbackScales.Length; s++)
            {
                float dist = DefaultOffsetSim * PullbackScales[s];
                for (int i = 0; i < CandidateAngleOffsets.Length; i++)
                {
                    float a = baseAngle + CandidateAngleOffsets[i];
                    var cand = origin + new Vec2(Mathf.Cos(a), Mathf.Sin(a)) * dist;
                    if (IsCleanWalkable(nav, cand, originZone, originComp)
                        && Mathf.Abs(nav.GroundHeight(cand.X, cand.Y) - originHeight) <= MapNavGrid.MaxStepHeight)
                        return SimTargetToWorldDelta(ground, cand);
                }
            }

            var settled = originComp != 0
                ? nav.NearestFreeInComponent(preferredCand, originComp, originZone)
                : nav.NearestFree(preferredCand, originZone);
            return SimTargetToWorldDelta(ground, settled);
        }

        static bool IsCleanWalkable(MapNavGrid nav, Vec2 pt, byte originZone, ushort originComp)
        {
            if (!nav.IsWalkablePoint(pt.X, pt.Y)) return false;
            if (originZone != MapNavGrid.ZoneOutside && nav.ZoneId(pt.X, pt.Y) != originZone) return false;
            if (originComp != 0 && nav.ComponentId(pt.X, pt.Y) != originComp) return false;
            return true;
        }

        static Vector3 SimTargetToWorldDelta(Vector3 ground, Vec2 targetSim)
        {
            float wx = targetSim.X * WorldScale.MetersPerUnit;
            float wz = targetSim.Y * WorldScale.MetersPerUnit;
            return new Vector3(wx - ground.x, WorldScale.GroundY(wx, wz) - ground.y, wz - ground.z);
        }

        internal void Show(Vector3 offset)
        {
            Offset = offset;
            if (!Visible) root.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (Visible) root.gameObject.SetActive(false);
        }

        internal static void Release(ref CharacterDouble copy)
        {
            if (copy == null) return;
            copy.Hide();
            if (copy.root != null) Object.Destroy(copy.root.gameObject);
            copy = null;
        }

        internal void CopyPose(UnitViews.Entry e)
        {
            if (!Visible) return;
            if (e.HiddenByFog || e.MeshHidden || e.Transform == null || !e.Transform.gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }
            foreach (var pair in bones)
            {
                if (pair.Key == null) continue;
                pair.Key.GetLocalPositionAndRotation(out var pos, out var rot);
                pair.Value.SetLocalPositionAndRotation(pos, rot);
                pair.Value.localScale = pair.Key.localScale;
            }
            root.position += Offset;
            for (int i = 0; i < Renderers.Length; i++)
                SyncRenderer(e.Renderers[i], Renderers[i]);
            SyncRenderer(e.Ring, ring);
        }

        void SyncRenderer(Renderer source, Renderer copy)
        {
            if (copy == null) return;
            copy.enabled = source != null && source.enabled && !source.forceRenderingOff && source.gameObject.activeInHierarchy;
            if (!copy.enabled) return;
            source.GetSharedMaterials(materials);
            copy.SetSharedMaterials(materials);
            source.GetPropertyBlock(block);
            copy.SetPropertyBlock(block);
            copy.shadowCastingMode = source.shadowCastingMode;
            copy.receiveShadows = source.receiveShadows;
            if (source is SkinnedMeshRenderer skin && copy is SkinnedMeshRenderer duplicate && skin.sharedMesh != null)
            {
                int count = skin.sharedMesh.blendShapeCount;
                for (int i = 0; i < count; i++)
                    duplicate.SetBlendShapeWeight(i, skin.GetBlendShapeWeight(i));
            }
        }
    }
}
