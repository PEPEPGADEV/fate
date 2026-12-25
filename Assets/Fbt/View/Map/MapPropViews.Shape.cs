using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>The look of one street prop, centred on its middle, for drawing that very prop away from its place.</summary>
    internal readonly struct PropShape
    {
        static readonly int InstanceColor = Shader.PropertyToID("_InstanceColor");
        static MaterialPropertyBlock tintBlock;

        public readonly Mesh Mesh;
        readonly Material[] materials;
        readonly Color? tint;
        // The lit part of a lantern is a mesh of its own on the map.
        readonly Mesh glow;
        readonly Material[] glowMaterials;
        readonly Vector3 glowOffset;

        public PropShape(Mesh mesh, Material[] materials, Color? tint, Mesh glow = null, Material[] glowMaterials = null, Vector3 glowOffset = default)
        {
            Mesh = mesh;
            this.materials = materials;
            this.tint = tint;
            this.glow = glow;
            this.glowMaterials = glowMaterials;
            this.glowOffset = glowOffset;
        }

        public bool IsValid => Mesh != null && materials != null;

        /// <summary>The same prop with other materials and no tint of its own; the lit part of a lantern is painted apart.</summary>
        public PropShape Repainted(System.Func<Material[], Material[]> skin, System.Func<Material[], Material[]> light) =>
            new PropShape(Mesh, skin(materials), null, glow, light(glowMaterials), glowOffset);

        /// <summary>Draws the prop for this frame at its own size.</summary>
        public void Draw(Vector3 center, Quaternion rotation)
        {
            if (!IsValid) return;
            MaterialPropertyBlock block = null;
            if (tint.HasValue)
            {
                block = tintBlock ??= new MaterialPropertyBlock();
                block.SetColor(InstanceColor, tint.Value);
            }
            var bounds = new Bounds(center, Vector3.one * (Mesh.bounds.size.magnitude + 0.5f));
            DrawPart(Mesh, materials, Matrix4x4.TRS(center, rotation, Vector3.one), bounds, block, ShadowCastingMode.On);
            if (glow != null && glowMaterials != null)
                DrawPart(glow, glowMaterials, Matrix4x4.TRS(center + rotation * glowOffset, rotation, Vector3.one), bounds, null, ShadowCastingMode.Off);
        }

        static void DrawPart(Mesh mesh, Material[] materials, Matrix4x4 matrix, Bounds bounds, MaterialPropertyBlock block, ShadowCastingMode shadows)
        {
            for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
                if (materials[i] != null)
                    Graphics.RenderMesh(new RenderParams(materials[i])
                    {
                        worldBounds = bounds,
                        matProps = block,
                        shadowCastingMode = shadows,
                        receiveShadows = shadows == ShadowCastingMode.On,
                    }, mesh, i, matrix);
        }
    }

    internal sealed partial class MapPropViews
    {
        /// <summary>The look of a prop by its id. A summoned prop that is already gone is known by its kind alone.</summary>
        internal bool TryGetPropShape(int propId, MapPropKind kind, bool snowThemed, out PropShape shape)
        {
            shape = default;
            if (propId < 0) return false;
            if (propId < slots.Length && slots[propId] != null)
            {
                var slot = slots[propId];
                EnsureTreeFlyMesh(slot);
                shape = new PropShape(slot.FlyMesh, slot.Materials, slot.HasTreeTint ? slot.TreeTint : (Color?)null, slot.LampGlowMesh, slot.LampGlowMaterials,
                    slot.LampGlowProxy != null ? slot.LampGlowProxy.transform.position - slot.StandingCenter : Vector3.zero);
            }
            else if (kind != MapPropKind.Car)
            {
                var template = GetProceduralTemplate(kind, snowThemed);
                if (template != null) shape = new PropShape(template.Mesh, template.Materials, null);
            }
            return shape.IsValid;
        }

        /// <summary>Where the middle of a prop is drawn now.</summary>
        internal bool TryGetPropPose(int propId, out Vector3 center, out Quaternion rotation)
        {
            center = default;
            rotation = Quaternion.identity;
            if ((uint)propId < (uint)slots.Length && slots[propId] != null)
            {
                var slot = slots[propId];
                EnsureTreeFlyMesh(slot);
                center = slot.StandingCenter;
                var proxy = slot.ShownMode == 2 ? slot.RestingProxy : slot.StandingProxy;
                if (proxy != null) proxy.transform.GetPositionAndRotation(out center, out rotation);
                return true;
            }
            if (!tempViews.TryGetValue(propId, out var temp) || temp.Go == null) return false;
            temp.Go.transform.GetPositionAndRotation(out center, out rotation);
            return true;
        }
    }
}
