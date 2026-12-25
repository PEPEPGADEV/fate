using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// The back cables: they haul a street prop into his hand (D), swing one over his head and hurl it (D with full hands),
    /// catch an enemy and bring them down (bare Q), and hold a spare trophy behind his back.
    /// Works on the bones after the clip is sampled, so every other moment stays with the clips.
    /// </summary>
    sealed class LancelotCables
    {
        enum Phase { Rest, Reach, Haul, Release, Strike, Grab, Lift, Fling, Prowl }

        const string BonePrefix = "backplug", RootSuffix = "_osg_root";
        // Four of the six cables reach out, the lowest pair keeps hanging.
        static readonly string[] Reaching = { "_a_l", "_a_r", "_b_l", "_b_r" };
        const float ReachShare = 0.8f, HaulTime = 0.22f, ReleaseTime = 0.22f, LostAfter = 0.35f, HaulLift = 0.45f, LiftReach = 0.35f, FlingTime = 0.12f, FlingLength = 1.8f;

        sealed class Chain
        {
            public Transform[] Bones;
            public Vector3[] Positions, Shaped;
            public Quaternion[] Rotations;
            public Vector2 Grip;
            public int Step;
        }

        readonly List<Chain> chains = new List<Chain>(4);
        Transform searched;
        Phase phase;
        float time, reachTime;
        Vector3 origin, target;
        Quaternion propRotation;
        PropShape prop;
        Vector3 extents;

        public bool IsReaching => phase == Phase.Reach;
        /// <summary>The thing is still on its way: nothing is in hand yet.</summary>
        public bool IsCarrying => phase == Phase.Reach || phase == Phase.Haul;

        public void Bind(Transform model)
        {
            if (model == null || searched == model) return;
            Clear();
            searched = model;
            foreach (var node in model.GetComponentsInChildren<Transform>(true))
            {
                if (!node.name.StartsWith(BonePrefix) || !node.name.EndsWith(RootSuffix)) continue;
                int index = System.Array.FindIndex(Reaching, side => node.name.EndsWith(side + RootSuffix));
                if (index < 0) continue;
                var bones = new List<Transform>();
                for (var bone = node; bone != null; bone = NextBone(bone)) bones.Add(bone);
                if (bones.Count < 3) continue;
                chains.Add(new Chain
                {
                    Bones = bones.ToArray(), Positions = new Vector3[bones.Count], Shaped = new Vector3[bones.Count], Rotations = new Quaternion[bones.Count],
                    Grip = new Vector2((index & 1) == 0 ? -1f : 1f, index < 2 ? 0.6f : -0.3f),
                });
            }
        }

        static Transform NextBone(Transform bone)
        {
            for (int i = 0; i < bone.childCount; i++)
                if (bone.GetChild(i).name.StartsWith(BonePrefix)) return bone.GetChild(i);
            return null;
        }

        /// <summary>He has a spare trophy: the lower pair of cables holds it while they are not busy.</summary>
        public bool Carries { get; set; }
        public bool IsGrabbing => phase == Phase.Grab;
        public bool IsLifting => phase == Phase.Lift;
        /// <summary>Where the ends of the cables are going now.</summary>
        public Vector3 Target => target;

        int flyFrame = -10;
        Vector3 raised, sparePlace, flingTo;
        Quaternion raisedTurn = Quaternion.identity;

        /// <summary>The ends fly forward by themselves; call on every frame of the flight.</summary>
        public void Fly(Vector3 position)
        {
            if (phase != Phase.Strike)
            {
                prop = default;
                extents = Vector3.one * 0.18f;
                time = 0f;
            }
            phase = Phase.Strike;
            target = position;
            flyFrame = Time.frameCount;
        }

        // A stride of a cable, how long it stands in it, and the feet from the middle of the body, in metres.
        const float Stride = 2.1f, StandShare = 0.55f, FootSide = 0.8f, FootAhead = 0.5f, FootLift = 0.55f;
        Vector3 prowlAt, prowlWay;
        float prowlRun;

        /// <summary>Places where a cable has just come down; whoever reads them clears them.</summary>
        public readonly List<Vector3> Steps = new List<Vector3>();

        /// <summary>He runs on the cables like on paws; call on every frame of the run with the way already done.</summary>
        public void Prowl(Vector3 body, Vector3 way, float run)
        {
            if (phase != Phase.Prowl)
            {
                prop = default;
                extents = Vector3.one * 0.3f;
                time = 0f;
                foreach (var chain in chains) chain.Step = int.MinValue;
            }
            phase = Phase.Prowl;
            prowlAt = body;
            prowlWay = way;
            prowlRun = run;
            target = body + way * FootAhead;
            flyFrame = Time.frameCount;
        }

        // Left front goes with right back, as in a trot.
        Vector3 Foot(Chain chain)
        {
            bool right = chain.Grip.x > 0f, front = chain.Grip.y > 0f;
            float shift = right == front ? 0f : 0.5f, turn = prowlRun / Stride + shift;
            int step = Mathf.FloorToInt(turn);
            float swing = Mathf.Clamp01((turn - step - StandShare) / (1f - StandShare));
            var side = Vector3.Cross(Vector3.up, prowlWay) * (right ? FootSide : -FootSide);
            var from = prowlAt + side + prowlWay * ((front ? FootAhead : -FootAhead) + (step - shift + 0.5f) * Stride - prowlRun);
            if (step != chain.Step)
            {
                chain.Step = step;
                Steps.Add(from);
            }
            return from + prowlWay * (Stride * Mathf.SmoothStep(0f, 1f, swing)) + Vector3.up * (0.04f + Mathf.Sin(swing * Mathf.PI) * FootLift);
        }

        /// <summary>They have caught somebody: <see cref="Follow"/> keeps the ends on the body.</summary>
        public void Grab()
        {
            phase = Phase.Grab;
            prop = default;
            extents = Vector3.one * 0.3f;
            time = 0f;
        }

        public void Follow(Vector3 point) => target = point;

        /// <summary>The prop is torn out and goes up over his head for the whole cast.</summary>
        public void Lift(Vector3 center, Quaternion rotation, in PropShape shape, float castTime)
        {
            Reach(center, rotation, shape, castTime);
            phase = Phase.Lift;
            reachTime = Mathf.Max(0.05f, castTime);
        }

        /// <summary>Where the lifted prop is held this frame.</summary>
        public void Raise(Vector3 point, Quaternion facing)
        {
            raised = point;
            raisedTurn = facing;
        }

        /// <summary>The lifted prop leaves the cables; they whip after it.</summary>
        public void Fling(Vector3 direction)
        {
            if (phase != Phase.Lift) return;
            phase = Phase.Fling;
            time = 0f;
            origin = target;
            flingTo = target + direction * FlingLength - Vector3.up * 0.5f;
            prop = default;
        }

        /// <summary>The place of the spare trophy: raised over the shoulders like a sting, where the camera sees it.</summary>
        public Vector3 SparePlace(Transform body)
        {
            var root = body.position + Vector3.up * 1.3f;
            int found = 0;
            var sum = Vector3.zero;
            foreach (var chain in chains)
                if (chain.Grip.y < 0f && chain.Bones[0] != null)
                {
                    sum += chain.Bones[0].position;
                    found++;
                }
            if (found > 0) root = sum / found;
            return sparePlace = root - body.forward * 0.4f + Vector3.up * 0.42f;
        }

        public void Clear()
        {
            chains.Clear();
            searched = null;
            Finish();
        }

        /// <summary>D began. The shape may be empty when the prop has no drawable copy: the cables still go for it.</summary>
        public void Reach(Vector3 center, Quaternion rotation, in PropShape shape, float castTime)
        {
            phase = Phase.Reach;
            time = 0f;
            reachTime = Mathf.Max(0.05f, castTime * ReachShare);
            origin = target = center;
            propRotation = rotation;
            prop = LancelotPaint.Take(shape);
            extents = shape.IsValid ? shape.Mesh.bounds.extents : Vector3.one * 0.4f;
        }

        /// <summary>The prop is his.</summary>
        public void Haul()
        {
            if (phase != Phase.Reach) return;
            phase = Phase.Haul;
            time = 0f;
        }

        /// <summary>The cast was broken: the cables let go.</summary>
        public void Release()
        {
            if (phase == Phase.Rest || phase == Phase.Release) return;
            phase = Phase.Release;
            prop = default;
            time = 0f;
        }

        public void Finish()
        {
            phase = Phase.Rest;
            prop = default;
        }

        /// <summary>Call after the clip is sampled, with the place the prop will have in hand. True on the frame it gets there.</summary>
        public bool Step(float dt, Vector3 heldCenter, Quaternion heldRotation, bool visible)
        {
            if (phase == Phase.Rest)
            {
                if (!Carries || !visible) return false;
                target = sparePlace;
                extents = Vector3.one * 0.12f;
                foreach (var chain in chains)
                    if (chain.Grip.y < 0f) Shape(chain, 1f);
                return false;
            }
            time += dt;
            bool arrived = false;
            float weight = 1f;
            switch (phase)
            {
                case Phase.Reach:
                    float reach = Mathf.Clamp01(time / reachTime);
                    weight = 1f - (1f - reach) * (1f - reach);
                    if (time > reachTime + LostAfter) Release();
                    break;
                case Phase.Haul:
                    float haul = Mathf.Clamp01(time / HaulTime);
                    float eased = haul * haul * (3f - 2f * haul);
                    target = Vector3.Lerp(origin, heldCenter, eased) + Vector3.up * (Mathf.Sin(haul * Mathf.PI) * HaulLift);
                    if (visible && haul < 1f) prop.Draw(target, Quaternion.Slerp(propRotation, heldRotation, eased));
                    if (haul >= 1f)
                    {
                        arrived = true;
                        phase = Phase.Release;
                        time = 0f;
                    }
                    break;
                case Phase.Strike:
                    weight = Mathf.Clamp01(0.4f + time / 0.06f);
                    if (Time.frameCount - flyFrame > 2) Release();
                    break;
                case Phase.Prowl:
                    weight = Mathf.Clamp01(0.4f + time / 0.06f);
                    if (Time.frameCount - flyFrame > 2) Release();
                    break;
                case Phase.Grab:
                    break;
                case Phase.Lift:
                    float up = Mathf.Clamp01(time / reachTime), pull = Mathf.SmoothStep(0f, 1f, (up - LiftReach) / (1f - LiftReach));
                    weight = Mathf.Clamp01(up / LiftReach);
                    target = Vector3.Lerp(origin, raised, pull) + Vector3.up * (Mathf.Sin(pull * Mathf.PI) * HaulLift);
                    if (visible && prop.IsValid) prop.Draw(target, Quaternion.Slerp(propRotation, LancelotHeld.FlyingTurn(prop.Mesh, raisedTurn), pull));
                    if (time > reachTime + LostAfter) Release();
                    break;
                case Phase.Fling:
                    float whip = Mathf.Clamp01(time / FlingTime);
                    target = Vector3.Lerp(origin, flingTo, 1f - (1f - whip) * (1f - whip));
                    if (whip >= 1f) Release();
                    break;
                case Phase.Release:
                    weight = 1f - Mathf.SmoothStep(0f, 1f, time / ReleaseTime);
                    if (time >= ReleaseTime) Finish();
                    break;
            }
            if (visible && weight > 1e-3f)
                foreach (var chain in chains) Shape(chain, weight, phase == Phase.Prowl ? Foot(chain) : (Vector3?)null);
            return arrived;
        }

        void Shape(Chain chain, float weight, Vector3? foot = null)
        {
            int n = chain.Bones.Length;
            if (chain.Bones[0] == null) return;
            float length = 0f;
            for (int i = 0; i < n; i++)
            {
                chain.Positions[i] = chain.Bones[i].position;
                chain.Rotations[i] = chain.Bones[i].rotation;
                if (i > 0) length += Vector3.Distance(chain.Positions[i - 1], chain.Positions[i]);
            }
            if (length < 1e-3f) return;

            var root = chain.Positions[0];
            var flat = target - root;
            flat.y = 0f;
            var side = flat.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            float spread = Mathf.Min(0.35f, Mathf.Max(extents.x, extents.z));
            var end = foot ?? target + side * (chain.Grip.x * spread) + Vector3.up * (chain.Grip.y * Mathf.Min(0.6f, extents.y));
            float span = Vector3.Distance(root, end);
            // Out of the back as the clip holds it, over the shoulder and down onto the prop.
            var leave = root + (chain.Positions[2] - root).normalized * Mathf.Min(0.6f, span * 0.4f) + Vector3.up * Mathf.Min(0.9f, span * 0.35f);
            var arrive = end + (root - end).normalized * (span * 0.3f) + Vector3.up * Mathf.Min(0.6f, span * 0.2f) + side * (chain.Grip.x * 0.25f);

            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) run += Vector3.Distance(chain.Positions[i - 1], chain.Positions[i]);
                float f = run / length, g = 1f - f;
                var point = g * g * g * root + 3f * g * g * f * leave + 3f * g * f * f * arrive + f * f * f * end;
                chain.Shaped[i] = Vector3.Lerp(chain.Positions[i], point, weight);
            }
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Min(i, n - 2);
                var turn = Quaternion.FromToRotation(chain.Positions[a + 1] - chain.Positions[a], chain.Shaped[a + 1] - chain.Shaped[a]);
                chain.Bones[i].SetPositionAndRotation(chain.Shaped[i], turn * chain.Rotations[i]);
            }
        }
    }
}
