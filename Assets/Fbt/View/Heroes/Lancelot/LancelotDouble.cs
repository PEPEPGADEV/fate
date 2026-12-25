using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// The dark double: what Lancelot steals from an enemy with bare hands is the enemy's own shape. He wears it while a stolen
    /// button is being used, and with R the shape itself is thrown. One body per drawn Lancelot, either worn or in flight.
    /// </summary>
    sealed class LancelotDouble
    {
        /// <summary>A pose of the owner's own clip. Times are seconds inside the clip.</summary>
        internal readonly struct Pose
        {
            public readonly string Clip;
            /// <summary>Where the windup starts and where the blow lands.</summary>
            public readonly float From, Hit;
            /// <summary>Degrees the body leans forward in flight.</summary>
            public readonly float Lean;

            public Pose(string clip, float from, float hit, float lean = 0f)
            {
                Clip = clip;
                From = from;
                Hit = hit;
                Lean = lean;
            }
        }

        internal sealed class Moves
        {
            public Pose Strike, Rush, Flight;
            /// <summary>The own move on Q: the cast, then what follows it blow by blow.</summary>
            public Pose[] Signature;
        }

        // By the name of the model, like the weapons in LancelotTrophies.
        static readonly Dictionary<string, Moves> known = new Dictionary<string, Moves>
        {
            ["li_shuwen"] = new Moves { Strike = new Pose("zp", 0.15f, 0.45f), Rush = new Pose("attack_3", 0.20f, 0.38f), Flight = new Pose("tt", 0.42f, 0.42f), Signature = new[] { new Pose("zp", 0.15f, 0.45f) } },
            ["ricardo"] = new Moves { Strike = new Pose("spell_five", 0f, 0.13f), Rush = new Pose("spell_throw", 0.45f, 0.55f), Flight = new Pose("spell_two", 0.86f, 0.86f), Signature = new[] { new Pose("attack_1", 0.10f, 0.20f), new Pose("attack_2", 0.12f, 0.30f), new Pose("spell_throw", 0.47f, 0.55f) } },
            ["bruno"] = new Moves { Strike = new Pose("zipper_punch", 0.15f, 0.47f), Rush = new Pose("dash", 0f, 0.08f), Flight = new Pose("zipper_dive_loop", 0.05f, 0.05f), Signature = new[] { new Pose("zipper_dive_start", 0.10f, 0.30f), new Pose("zipper_dive_loop", 0f, 0.10f) } },
            ["rohan"] = new Moves { Strike = new Pose("grab", 0.05f, 0.24f), Rush = new Pose("dash", 0f, 0.13f), Flight = new Pose("atk_8h", 0.25f, 0.25f), Signature = new[] { new Pose("grab", 0.05f, 0.24f) } },
            ["kira"] = new Moves { Strike = new Pose("grab", 0.05f, 0.22f), Rush = new Pose("dash", 0f, 0.09f), Flight = new Pose("dash", 0f, 0f, lean: 30f), Signature = new[] { new Pose("grab", 0.05f, 0.22f), new Pose("thumb_click", 0.10f, 0.36f) } },
        };

        const int PointCount = 16;
        // After the blow the pose only drifts on, so that the eye can read it.
        const float AfterRate = 0.4f, FlyClearance = 0.1f;

        GameObject prefab, body;
        Animation clips;
        Bodygroups groups;
        Transform[] points = System.Array.Empty<Transform>();
        Moves moves;
        Pose pose;
        float age, blowAt, life;
        int turns, flownFrame;

        /// <summary>Lancelot is this shape now.</summary>
        public bool IsWorn { get; private set; }
        public bool IsFlying { get; private set; }
        /// <summary>The middle of the body where it was drawn last.</summary>
        public Vector3 Center { get; private set; }

        /// <summary>The own moves of this model, or null when its hero has a weapon to steal or is not known.</summary>
        public static Moves MovesOf(GameObject model)
        {
            if (model == null) return null;
            if (model == asked) return askedMoves; // asked every frame, and a name is a new string every time
            asked = model;
            return askedMoves = known.TryGetValue(model.name, out var moves) ? moves : null;
        }

        static GameObject asked;
        static Moves askedMoves;

        /// <summary>Makes the body ahead of time, when the shape is stolen.</summary>
        public void Prepare(GameObject model, Transform parent, int layer, bool ownShape = false)
        {
            if (model == prefab && body != null) return;
            Clear();
            moves = MovesOf(model);
            if (moves == null && !ownShape) return;
            prefab = model;
            body = Object.Instantiate(model, parent);
            body.name = "Lancelot double";
            body.hideFlags = HideFlags.DontSave;
            clips = body.GetComponentInChildren<Animation>(true);
            foreach (var behaviour in body.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
            foreach (var node in body.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = layer;
            if (clips != null) clips.Stop();
            var renderers = body.GetComponentsInChildren<Renderer>(true);
            groups = body.TryGetComponent(out Bodygroups own) ? own : body.AddComponent<Bodygroups>();
            groups.Init(renderers);
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = LancelotTrophies.Darkened(materials[i]);
                renderer.sharedMaterials = materials;
                if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
            points = Spread(renderers);
            body.SetActive(false);
        }

        public void WearStrike(float cast, float after, int turns = 0)
        {
            if (moves != null) Wear(moves.Strike, cast, after, turns);
        }

        /// <summary>One part of the own move, by its number. False when the shape has none.</summary>
        public bool WearSignature(int part, float lead, float after)
        {
            if (moves?.Signature == null || part >= moves.Signature.Length) return false;
            Wear(moves.Signature[part], lead, after, 0);
            return true;
        }

        public void WearRush(float cast, float after)
        {
            if (moves != null) Wear(moves.Rush, cast, after, 0);
        }

        void Wear(in Pose next, float cast, float after, int spins)
        {
            if (body == null) return;
            pose = next;
            blowAt = cast;
            life = cast + after;
            turns = spins;
            age = 0f;
            IsFlying = false;
            IsWorn = true;
        }

        /// <summary>The body of Lancelot himself, somewhere else than he is: the shape stands in one moment of one clip.</summary>
        public void Stand(string clip, float time, Vector3 position, Quaternion rotation, bool visible)
        {
            if (body == null) return;
            pose = new Pose(clip, time, time);
            Place(position, rotation, time, visible);
        }

        public GameObject Model => prefab;
        public Transform Body => body != null ? body.transform : null;

        public void TakeOff()
        {
            IsWorn = false;
            if (!IsFlying) Hide();
        }

        /// <summary>Draws the worn body on Lancelot's place. False on the frame it is over.</summary>
        public bool StepWorn(float dt, Vector3 position, Quaternion rotation, bool visible)
        {
            age += dt;
            if (body == null || age >= life)
            {
                TakeOff();
                return false;
            }
            float share = Mathf.Clamp01(age / blowAt);
            // With turns the blow is reached early and the body spins around with the arm out.
            float reach = turns > 0 ? Mathf.Clamp01(share * 4f) : share;
            float time = Mathf.Lerp(pose.From, pose.Hit, reach) + Mathf.Max(0f, age - blowAt) * AfterRate;
            Place(position, rotation * Quaternion.Euler(0f, turns * 360f * share, 0f), time, visible);
            return true;
        }

        /// <summary>Call on every frame of the flight; the first frame without a call ends it.</summary>
        public bool Fly(GameObject model, Vector3 position, Quaternion rotation)
        {
            if (body == null || model != prefab || IsWorn) return false;
            pose = moves.Flight;
            IsFlying = true;
            flownFrame = Time.frameCount;
            rotation *= Quaternion.Euler(pose.Lean, 0f, 0f);
            Place(position, rotation, pose.Hit, true);
            // The clip stands on its feet or jumps; in flight the middle of the body goes along the path.
            var shift = position - Center;
            float low = float.PositiveInfinity;
            foreach (var point in points) low = Mathf.Min(low, point.position.y);
            shift.y += Mathf.Max(0f, WorldScale.GroundY(position.x, position.z) + FlyClearance - low - shift.y);
            body.transform.position += shift;
            Center += shift;
            return true;
        }

        /// <summary>True once, when the thrown body has just arrived or is no longer seen.</summary>
        public bool HasLanded()
        {
            if (!IsFlying || flownFrame == Time.frameCount) return false;
            IsFlying = false;
            Hide();
            return true;
        }

        /// <summary>A random place on the body.</summary>
        public Vector3 RandomPoint()
        {
            var point = points.Length > 0 ? points[Random.Range(0, points.Length)] : null;
            return point != null ? point.position : Center;
        }

        public void Clear()
        {
            IsWorn = IsFlying = false;
            ViewRuntimeUtils.DestroySafe(ref body);
            prefab = null;
            clips = null;
            groups = null;
            moves = null;
            points = System.Array.Empty<Transform>();
        }

        void Hide()
        {
            if (body != null && body.activeSelf) body.SetActive(false);
        }

        void Place(Vector3 position, Quaternion rotation, float time, bool visible)
        {
            if (body.activeSelf != visible) body.SetActive(visible);
            body.transform.SetPositionAndRotation(position, rotation);
            var state = clips != null ? clips[pose.Clip] : null;
            if (state != null)
            {
                time = Mathf.Min(time, state.length);
                state.clip.SampleAnimation(clips.gameObject, time);
                groups.ApplyAt(state.clip, time);
            }
            if (points.Length == 0)
            {
                Center = position + Vector3.up;
                return;
            }
            var box = new Bounds(points[0].position, Vector3.zero);
            foreach (var point in points) box.Encapsulate(point.position);
            Center = box.center;
        }

        // Bones that carry the mesh, picked one by one as far as possible from each other: hands and faces have too many of them.
        static Transform[] Spread(Renderer[] renderers)
        {
            var all = new List<Transform>();
            foreach (var renderer in renderers)
            {
                if (!renderer.enabled || !(renderer is SkinnedMeshRenderer { sharedMesh: { isReadable: true } mesh } skin)) continue;
                var bones = skin.bones;
                var used = new bool[bones.Length];
                foreach (var weight in mesh.GetAllBoneWeights())
                    if (weight.weight > 0.3f && weight.boneIndex < used.Length) used[weight.boneIndex] = true;
                for (int i = 0; i < bones.Length; i++)
                    if (used[i] && bones[i] != null && !all.Contains(bones[i])) all.Add(bones[i]);
            }
            if (all.Count <= PointCount) return all.ToArray();
            var picked = new Transform[PointCount];
            var distance = new float[all.Count];
            for (int i = 0; i < distance.Length; i++) distance[i] = float.PositiveInfinity;
            int next = 0;
            for (int n = 0; n < PointCount; n++)
            {
                picked[n] = all[next];
                var from = picked[n].position;
                int far = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    distance[i] = Mathf.Min(distance[i], (all[i].position - from).sqrMagnitude);
                    if (distance[i] > distance[far]) far = i;
                }
                next = far;
            }
            return picked;
        }
    }
}
