using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// A copy in Lancelot's hand at its own size: the very prop taken from the map, or the weapon of the enemy he caught.
    /// It follows the weapon bone of the clips; the same thing flies after R.
    /// </summary>
    sealed class LancelotHeld
    {
        const float SpinDegrees = 900f, JavelinLength = 2.4f, FlyClearance = 0.1f, StandingHeight = 2f;

        /// <summary>How a thing is held, in the space of its own mesh.</summary>
        internal sealed class Hold
        {
            public Vector3 Grip;
            public Quaternion ToHand;
            public float Fore, Aft, Clearance, Radius;
            public float Length => Fore + Aft;
        }

        static readonly Dictionary<Mesh, Hold> holds = new Dictionary<Mesh, Hold>();

        LancelotProp prop = LancelotProp.None;
        GameObject trophyModel;
        PropShape shape;
        Hold hold;
        Vector3 gripPoint, axis;

        public bool IsKnown => hold != null && shape.IsValid;

        public void Sync(MapPropViews props, in LancelotProp held)
        {
            if (held.Equals(prop) && (held.IsNone || shape.IsValid)) return;
            prop = held;
            hold = props.TryGetPropShape(held.Id, held.Kind, held.SnowThemed, out shape) ? HoldOf(shape.Mesh) : null;
            shape = LancelotPaint.Take(shape);
        }

        /// <summary>The weapon of the hero drawn with this model; unknown when that hero has none.</summary>
        public void SyncTrophy(GameObject model)
        {
            if (model == trophyModel && (model == null || hold == null || shape.IsValid)) return;
            trophyModel = model;
            var copy = LancelotTrophies.Of(model);
            shape = copy?.Shape ?? default;
            hold = copy?.Hold;
        }

        public void Clear()
        {
            prop = LancelotProp.None;
            trophyModel = null;
            shape = default;
            hold = null;
        }

        public void Draw(Vector3 center, Quaternion rotation) => shape.Draw(center, rotation);

        /// <summary>Metres from end to end of the held thing.</summary>
        public float Length => hold.Length;

        /// <summary>A place on the held thing: 0 is its near end, 1 the far one.</summary>
        public Vector3 PointAlong(float share) => gripPoint + axis * Mathf.Lerp(-hold.Aft, hold.Fore, share);

        /// <summary>
        /// Where the thing is while the clip holds the pole. A long thing would go through the ground, so it is lifted to lie on it;
        /// <paramref name="planted"/> slides it through the hand instead, for the turn over the pole.
        /// </summary>
        public bool TryPose(Transform bone, bool planted, out Vector3 center, out Quaternion rotation)
        {
            center = default;
            rotation = Quaternion.identity;
            if (bone == null || !IsKnown) return false;
            bone.GetPositionAndRotation(out gripPoint, out var held);
            axis = held * Vector3.forward;
            var farEnd = gripPoint + axis * hold.Fore;
            var nearEnd = gripPoint - axis * hold.Aft;
            float farRoom = gripPoint.y - WorldScale.GroundY(farEnd.x, farEnd.z) - hold.Clearance;
            float nearRoom = gripPoint.y - WorldScale.GroundY(nearEnd.x, nearEnd.z) - hold.Clearance;
            var slide = Vector3.zero;
            if (planted && Mathf.Abs(axis.y) > 0.4f)
            {
                float sunk = axis.y < 0f ? -axis.y * hold.Fore - farRoom : axis.y * hold.Aft - nearRoom;
                if (sunk > 0f) slide = axis * (sunk / axis.y);
            }
            else
            {
                float y = Mathf.Clamp(axis.y, Mathf.Clamp(-farRoom / hold.Fore, -1f, 0.95f), Mathf.Clamp(nearRoom / Mathf.Max(0.05f, hold.Aft), -0.95f, 1f));
                if (Mathf.Abs(y - axis.y) > 1e-4f)
                {
                    var flat = new Vector3(axis.x, 0f, axis.z);
                    if (flat.sqrMagnitude < 1e-6f) flat = bone.root.forward;
                    var lifted = flat.normalized * Mathf.Sqrt(1f - y * y) + Vector3.up * y;
                    held = Quaternion.FromToRotation(axis, lifted) * held;
                    axis = lifted;
                }
            }
            gripPoint += slide;
            rotation = held * hold.ToHand;
            center = gripPoint - rotation * hold.Grip;
            return true;
        }

        /// <summary>After <see cref="TryPose"/>: turns a gun in the same hand so that its barrel looks along <paramref name="forward"/>.</summary>
        public void Aim(Vector3 forward, out Vector3 center, out Quaternion rotation)
        {
            rotation = Quaternion.LookRotation(Vector3.up, Vector3.Cross(Vector3.up, forward)) * hold.ToHand;
            center = gripPoint - rotation * hold.Grip;
        }

        /// <summary>Hangs in the air by its middle, along <paramref name="along"/>.</summary>
        public void DrawAcross(Vector3 middle, Vector3 along, Vector3 side)
        {
            float low = middle.y - Mathf.Abs(along.y) * hold.Length * 0.5f, ground = WorldScale.GroundY(middle.x, middle.z) + FlyClearance;
            if (low < ground) middle.y += ground - low;
            axis = along;
            gripPoint = middle - along * ((hold.Fore - hold.Aft) * 0.5f);
            var rotation = Quaternion.LookRotation(along, side) * hold.ToHand;
            shape.Draw(gripPoint - rotation * hold.Grip, rotation);
        }

        /// <summary>The turn in which a thing flies towards <paramref name="facing"/>.</summary>
        public static Quaternion FlyingTurn(Mesh mesh, Quaternion facing) => facing * HoldOf(mesh).ToHand;

        /// <summary>A long thing flies head first and rolls, a short one turns like a propeller.</summary>
        public static bool DrawThrown(MapPropViews props, in LancelotProp thrown, Vector3 position, Quaternion rotation, float elapsed)
        {
            if (!props.TryGetPropShape(thrown.Id, thrown.Kind, thrown.SnowThemed, out var shape)) return false;
            var hold = HoldOf(shape.Mesh);
            DrawFlying(LancelotPaint.Take(shape), hold, hold.Length > JavelinLength, position, rotation, elapsed);
            return true;
        }

        /// <summary>A stolen blade returns point first, a bat or a gun turns over.</summary>
        public static bool DrawThrownTrophy(GameObject model, Vector3 position, Quaternion rotation, float elapsed)
        {
            var copy = LancelotTrophies.Of(model);
            if (copy == null) return false;
            DrawFlying(copy.Shape, copy.Hold, !copy.Tumbles, position, rotation, elapsed);
            return true;
        }

        static void DrawFlying(in PropShape shape, Hold hold, bool javelin, Vector3 position, Quaternion rotation, float elapsed)
        {
            var turn = javelin ? Quaternion.Euler(0f, 0f, elapsed * SpinDegrees) : Quaternion.Euler(0f, elapsed * SpinDegrees, 0f);
            position.y = Mathf.Max(position.y, WorldScale.GroundY(position.x, position.z) + hold.Radius + FlyClearance);
            shape.Draw(position, rotation * turn * hold.ToHand);
        }

        /// <summary>Turns a mesh so that <paramref name="along"/> follows the weapon bone and <paramref name="side"/> looks away from the forearm.</summary>
        internal static Quaternion Frame(Vector3 along, Vector3 side) =>
            Quaternion.Inverse(Quaternion.LookRotation(along, Vector3.Cross(along, side)));

        /// <summary>The middle of the cut of a mesh across <paramref name="along"/>.</summary>
        internal static Vector3 Section(IReadOnlyList<Vector3> vertices, int[] triangles, Vector3 along, float level)
        {
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            for (int i = 0; i < triangles.Length; i++)
            {
                var p = vertices[triangles[i]];
                var q = vertices[triangles[i % 3 == 2 ? i - 2 : i + 1]];
                float dp = Vector3.Dot(p, along) - level, dq = Vector3.Dot(q, along) - level;
                if (dp > 0f == dq > 0f) continue;
                var cut = Vector3.Lerp(p, q, dp / (dp - dq));
                min = Vector3.Min(min, cut);
                max = Vector3.Max(max, cut);
            }
            return min.x <= max.x ? (min + max) * 0.5f : along * level;
        }

        // ------------------------------------------------------------------ where to hold a thing

        static Hold HoldOf(Mesh mesh)
        {
            if (holds.TryGetValue(mesh, out var known)) return known;
            if (holds.Count >= 128) holds.Clear();
            return holds[mesh] = Measure(mesh);
        }

        static Hold Measure(Mesh mesh)
        {
            var vertices = mesh.vertices;
            // The map bakes its props with their turn, so the box of the mesh is not the box of the thing.
            double xx = 0, zz = 0, xz = 0;
            foreach (var v in vertices)
            {
                xx += v.x * v.x;
                zz += v.z * v.z;
                xz += v.x * v.z;
            }
            float angle = System.Math.Abs(xz) < 0.02 * (xx + zz) ? 0f : 0.5f * Mathf.Atan2((float)(2 * xz), (float)(xx - zz));
            var axes = new[] { new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), Vector3.up, new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) };
            var low = Vector3.positiveInfinity;
            var high = Vector3.negativeInfinity;
            foreach (var v in vertices)
                for (int k = 0; k < 3; k++)
                {
                    float d = Vector3.Dot(v, axes[k]);
                    low[k] = Mathf.Min(low[k], d);
                    high[k] = Mathf.Max(high[k], d);
                }
            var size = high - low;
            // A standing thing is held by its foot; one that is as wide as it is tall still counts as standing, and so does a tree with a broad crown.
            int a = size.y >= Mathf.Max(size.x, size.z) * 0.95f || size.y > StandingHeight ? 1 : size.x >= size.z ? 0 : 2;
            int b = (a + 1) % 3, c = (a + 2) % 3;
            int s = size[b] <= size[c] ? b : c, o = b + c - s;
            float length = size[a];

            // First as a shaft (a tree by the foot of its trunk, so that the crown stays away from him);
            // if it is too thick there to close a hand around, by the edge of its end.
            float thick = 0.5f * Mathf.Max(size[s], size[o]);
            float aft = thick > 0.6f ? 0.25f : Mathf.Clamp(length * 0.3f, 0.3f, 1.2f);
            Section(aft, out var middle, out var half);
            bool shaft = length > 1f && Mathf.Max(half.x, half.y) < 0.2f;
            if (!shaft)
            {
                aft = length * 0.15f;
                Section(aft, out middle, out half);
                middle.x -= Mathf.Max(0f, half.x - 0.05f);
            }
            return new Hold
            {
                Grip = axes[a] * (low[a] + aft) + axes[s] * middle.x + axes[o] * middle.y,
                ToHand = Frame(axes[a], axes[s]),
                Aft = aft,
                Fore = length - aft,
                Clearance = Mathf.Min(0.35f, 0.5f * size[s]),
                Radius = Mathf.Min(1.6f, thick),
            };

            // The cut of the mesh across its length, along the two other axes.
            void Section(float from, out Vector2 center, out Vector2 extent)
            {
                float level = low[a] + from;
                var min = Vector2.positiveInfinity;
                var max = Vector2.negativeInfinity;
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i++)
                {
                    var p = vertices[triangles[i]];
                    var q = vertices[triangles[i % 3 == 2 ? i - 2 : i + 1]];
                    float dp = Vector3.Dot(p, axes[a]) - level, dq = Vector3.Dot(q, axes[a]) - level;
                    if (dp > 0f == dq > 0f) continue;
                    var cut = Vector3.Lerp(p, q, dp / (dp - dq));
                    var point = new Vector2(Vector3.Dot(cut, axes[s]), Vector3.Dot(cut, axes[o]));
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                bool found = min.x <= max.x;
                center = found ? (min + max) * 0.5f : new Vector2((low[s] + high[s]) * 0.5f, (low[o] + high[o]) * 0.5f);
                extent = found ? (max - min) * 0.5f : new Vector2(size[s], size[o]) * 0.5f;
            }
        }
    }
}
