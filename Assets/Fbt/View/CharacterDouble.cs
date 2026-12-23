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

        const float DefaultOffsetMeters = 1.65f;
        const float MaxGroundSnapDeltaMeters = 1.2f;

        internal readonly Renderer[] Renderers;
        internal Renderer Ring => ring;
        internal Vector3 Offset { get; private set; }
        internal bool Visible => root != null && root.gameObject.activeSelf;

        internal CharacterDouble(UnitViews.Entry e)
        {
            root = new GameObject("Character double").transform;
            root.gameObject.hideFlags = HideFlags.DontSave;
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
                copy.updateWhenOffscreen = true;
                copy.forceMatrixRecalculationPerRender = true;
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
            float dx = Mathf.Cos(baseAngle) * DefaultOffsetMeters;
            float dz = Mathf.Sin(baseAngle) * DefaultOffsetMeters;
            float targetWx = ground.x + dx;
            float targetWz = ground.z + dz;
            float dy = 0f;

            if (nav == null || !nav.IsLoaded)
            {
                dy = WorldScale.GroundY(targetWx, targetWz) - ground.y;
            }
            else
            {
                var origin = simOrigin ?? WorldScale.ToSim(ground);
                var targetSim = new Vec2(targetWx / WorldScale.MetersPerUnit, targetWz / WorldScale.MetersPerUnit);
                byte originZone = nav.ZoneId(origin.X, origin.Y);
                if (nav.IsWalkablePoint(targetSim.X, targetSim.Y)
                    && (originZone == MapNavGrid.ZoneOutside || nav.ZoneId(targetSim.X, targetSim.Y) == originZone))
                {
                    float deltaY = WorldScale.GroundY(targetWx, targetWz) - ground.y;
                    if (Mathf.Abs(deltaY) <= MaxGroundSnapDeltaMeters)
                        dy = deltaY;
                }
            }

            return new Vector3(dx, dy, dz);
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
            if (copy.root != null)
            {
                var go = copy.root.gameObject;
                ViewRuntimeUtils.DestroySafe(ref go);
            }
            copy = null;
        }

        internal void CopyPose(UnitViews.Entry e)
        {
            if (!Visible) return;
            if (!CopySkeleton(e)) return;
            root.position += Offset;
            SyncAllRenderers(e);
            SyncRenderer(e.Ring, ring);
        }

        /// <summary>
        /// Mirrors the live unit's exact post-animation skeleton, geosets, materials, and optional ground-flat ring
        /// onto an arbitrary world position (e.g. a hallucination/flashback projection in another map zone).
        /// </summary>
        internal void CopyPoseAt(UnitViews.Entry e, Vector3 worldPos, bool showRing, float ringGroundY)
        {
            if (e == null || e.HiddenByFog || e.MeshHidden || e.Transform == null || !e.Transform.gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }
            if (!Visible) root.gameObject.SetActive(true);
            if (!CopySkeleton(e)) return;
            root.position = worldPos;
            SyncAllRenderers(e);
            if (ring != null)
            {
                if (showRing)
                {
                    SyncRenderer(e.Ring, ring);
                    if (ring.enabled)
                        ring.transform.SetPositionAndRotation(new Vector3(worldPos.x, ringGroundY + 0.045f, worldPos.z), Quaternion.identity);
                }
                else
                {
                    ring.enabled = false;
                }
            }
        }

        bool CopySkeleton(UnitViews.Entry e)
        {
            if (e == null || e.HiddenByFog || e.MeshHidden || e.Transform == null || !e.Transform.gameObject.activeInHierarchy)
            {
                Hide();
                return false;
            }
            foreach (var pair in bones)
            {
                if (pair.Key == null) continue;
                pair.Key.GetLocalPositionAndRotation(out var pos, out var rot);
                pair.Value.SetLocalPositionAndRotation(pos, rot);
                pair.Value.localScale = pair.Key.localScale;
            }
            return true;
        }

        void SyncAllRenderers(UnitViews.Entry e)
        {
            for (int i = 0; i < Renderers.Length; i++)
                SyncRenderer(e.Renderers[i], Renderers[i]);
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
