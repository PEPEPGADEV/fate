using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// The pole and the sword of the model. Every clip carries both on their own bones; only the weapon that is really in hand
    /// is shown. The same two meshes are drawn in flight after R.
    /// </summary>
    sealed class LancelotHands
    {
        const string PoleMesh = "weapon_pole_mesh", SwordMesh = "weapon_sword_mesh", PoleBone = "weapon_pole", SwordBone = "weapon_sword", HandBone = "wrist_r", OtherHandBone = "wrist_l", HeadBone = "head";
        const float Hidden = 1e-4f, PoleLength = 2f, SwordLength = 1.65f, SpinDegrees = 900f;

        sealed class Thrown
        {
            public Mesh Mesh;
            public Material[] Materials;
            /// <summary>From the mesh to the thing that lies along z with its middle at zero, and from there to its bone.</summary>
            public Matrix4x4 Fit, ToBone;
        }

        static Thrown thrownPole, thrownSword;

        Transform pole, sword, grip, other, head, searched;

        /// <summary>The right hand of the drawn model, or null while it is not found.</summary>
        public Transform Grip => grip;
        /// <summary>The left hand.</summary>
        public Transform Other => other;
        public Transform Head => head;
        /// <summary>The bone every clip moves as the pole.</summary>
        public Transform Pole => pole;

        public void Bind(Transform model)
        {
            if (model == null || searched == model) return;
            Clear();
            searched = model;
            foreach (var node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == PoleBone) pole = node;
                else if (node.name == SwordBone) sword = node;
                else if (node.name == HandBone) grip = node;
                else if (node.name == OtherHandBone) other = node;
                else if (node.name == HeadBone) head = node;
            }
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name == PoleMesh) thrownPole ??= Capture(skin, PoleBone, PoleLength);
                else if (skin.name == SwordMesh) thrownSword ??= Capture(skin, SwordBone, SwordLength);
            }
        }

        public void Clear() => searched = pole = sword = grip = other = head = null;

        /// <summary>A place on the sword of the model, from the pommel at 0 to the point at 1.</summary>
        public Vector3 SwordPoint(float share)
        {
            if (sword == null || thrownSword == null) return grip != null ? grip.position : Vector3.zero;
            return sword.TransformPoint(thrownSword.ToBone.MultiplyPoint3x4(Vector3.forward * ((share - 0.5f) * SwordLength)));
        }

        /// <summary>Call after the clip is sampled.</summary>
        public void Show(bool poleShown, bool swordShown)
        {
            Apply(pole, poleShown);
            Apply(sword, swordShown);
        }

        static void Apply(Transform bone, bool shown)
        {
            if (bone != null) bone.localScale = Vector3.one * (shown ? 1f : Hidden);
        }

        // In the space of its bone the weapon lies along one axis: centre it and put the end away from the hand forward.
        static Thrown Capture(SkinnedMeshRenderer skin, string boneName, float length)
        {
            var mesh = skin.sharedMesh;
            int bone = Array.FindIndex(skin.bones, b => b != null && b.name == boneName);
            if (mesh == null || bone < 0 || mesh.vertexCount == 0) return null;
            var bind = mesh.bindposes[bone];
            var vertices = mesh.vertices;
            var bounds = new Bounds(bind.MultiplyPoint3x4(vertices[0]), Vector3.zero);
            foreach (var vertex in vertices) bounds.Encapsulate(bind.MultiplyPoint3x4(vertex));
            var size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            if (size[axis] <= 1e-5f) return null;
            var along = Vector3.zero;
            along[axis] = bounds.center[axis] >= 0f ? 1f : -1f;
            var laid = Matrix4x4.TRS(Vector3.zero, Quaternion.FromToRotation(along, Vector3.forward), Vector3.one * (length / size[axis])) * Matrix4x4.Translate(-bounds.center);
            return new Thrown { Mesh = mesh, Materials = skin.sharedMaterials, Fit = laid * bind, ToBone = laid.inverse };
        }

        /// <summary>The pole turns like a propeller, the sword flies point first.</summary>
        public static void DrawThrown(bool pole, Vector3 position, Quaternion rotation, float elapsed)
        {
            var thrown = pole ? thrownPole : thrownSword;
            if (thrown?.Mesh == null) return;
            var turn = pole ? Quaternion.Euler(0f, elapsed * SpinDegrees, 0f) : Quaternion.Euler(0f, 0f, elapsed * SpinDegrees);
            var matrix = Matrix4x4.TRS(position, rotation * turn, Vector3.one) * thrown.Fit;
            for (int i = 0; i < thrown.Mesh.subMeshCount && i < thrown.Materials.Length; i++)
                if (thrown.Materials[i] != null)
                    Graphics.RenderMesh(new RenderParams(thrown.Materials[i]) { worldBounds = new Bounds(position, Vector3.one * 4f) }, thrown.Mesh, i, matrix);
        }
    }
}
