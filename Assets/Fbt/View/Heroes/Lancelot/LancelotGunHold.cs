using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// The guns of T in both hands. No clip holds a long gun, so the clip keeps the legs and the body, and the arms are led to the gun:
    /// low across the body while he walks, at the shoulder while he fires, the gatling at the hip.
    /// </summary>
    sealed class LancelotGunHold
    {
        const float RaiseRate = 14f, HoldRate = 9f, KickFade = 11f, SpinUp = 4200f, SpinTop = 1500f;

        sealed class Model
        {
            public PropShape Body, Barrels;
            /// <summary>Places in the gun: forward (z) and up (y) from the right hand.</summary>
            public Vector3 Grip, Fore, Muzzle, Shell;
            public float Butt;
            public bool Heavy;
            /// <summary>For the clips that swing the weapon.</summary>
            public Quaternion ToHand;
        }

        // The skin of the arms hangs on helper bones beside the skeleton; they are carried along by hand.
        struct Follower
        {
            public Transform Bone, Lead;
            Vector3 place;
            Quaternion turn;

            public void Remember()
            {
                if (Bone == null || Lead == null) return;
                var back = Quaternion.Inverse(Lead.rotation);
                place = back * (Bone.position - Lead.position);
                turn = back * Bone.rotation;
            }

            public void Restore()
            {
                if (Bone != null && Lead != null) Bone.SetPositionAndRotation(Lead.position + Lead.rotation * place, Lead.rotation * turn);
            }
        }

        sealed class Arm
        {
            public Transform Upper, Lower, Hand, Index, Pinky, Middle;
            public Follower[] Skin;

            public bool IsWhole => Upper != null && Lower != null && Hand != null && Index != null && Pinky != null && Middle != null;

            /// <summary>Puts the palm on a place with the fingers along one way and the thumb side along another.</summary>
            public void Lead(Vector3 palm, Vector3 fingers, Vector3 thumb, Vector3 elbow, float weight)
            {
                for (int i = 0; i < Skin.Length; i++) Skin[i].Remember();
                var clipTurn = Hand.rotation;
                // The hand turns first, so that the wrist is led to where the turned palm needs it.
                Turn(fingers, thumb, 1f);
                var toPalm = (Index.position + Pinky.position) * 0.5f - Hand.position;
                Hand.rotation = clipTurn;
                UnitViews.SolveHeiTwoBoneArmIK(Upper, Lower, null, Hand, palm - toPalm, elbow, weight);
                Turn(fingers, thumb, weight);
                for (int i = 0; i < Skin.Length; i++) Skin[i].Restore();
            }

            void Turn(Vector3 fingers, Vector3 thumb, float weight)
            {
                var now = Quaternion.LookRotation(Middle.position - Hand.position, Index.position - Pinky.position);
                var goal = Quaternion.LookRotation(fingers, thumb) * Quaternion.Inverse(now) * Hand.rotation;
                Hand.rotation = Quaternion.Slerp(Hand.rotation, goal, weight);
            }
        }

        static readonly Dictionary<LancelotWeapon, Model> models = new Dictionary<LancelotWeapon, Model>();
        static Model gatling;

        Arm right, left;
        Transform searched;
        float hold, raise, kick, spinSpeed, spin;
        Vector3 center;
        Quaternion rotation = Quaternion.identity;
        Model shown;

        public bool IsShown { get; private set; }
        public Vector3 Muzzle => center + rotation * (shown?.Muzzle ?? Vector3.zero);
        public Vector3 Shell => center + rotation * (shown?.Shell ?? Vector3.zero);
        public Vector3 PointAlong(float share) => shown == null ? center : center + rotation * Vector3.Lerp(new Vector3(0f, shown.Muzzle.y, shown.Butt), shown.Muzzle, share);

        public void Kick(float power) => kick = Mathf.Min(1.4f, kick + power);

        public void Clear()
        {
            searched = null;
            right = left = null;
            shown = null;
            IsShown = false;
            hold = raise = kick = spinSpeed = 0f;
        }

        public void Bind(Transform model)
        {
            if (model == null || searched == model) return;
            searched = model;
            var bones = new Dictionary<string, Transform>();
            foreach (var node in model.GetComponentsInChildren<Transform>(true)) bones[node.name] = node;
            right = ArmOf(bones, "r");
            left = ArmOf(bones, "l");
        }

        static Arm ArmOf(Dictionary<string, Transform> bones, string side)
        {
            Transform Bone(string name) => bones.TryGetValue(name, out var found) ? found : null;
            Transform upper = Bone("arm_" + side), lower = Bone("forearm_" + side);
            var arm = new Arm
            {
                Upper = upper, Lower = lower, Hand = Bone("wrist_" + side), Index = Bone("index_a_" + side), Middle = Bone("middle_a_" + side), Pinky = Bone($"pinky_a_{side}_jo"),
                Skin = new[]
                {
                    new Follower { Bone = Bone($"sarm_{side}_a_wj"), Lead = upper },
                    new Follower { Bone = Bone($"elbow_{side}_a_ex_wj"), Lead = lower },
                    new Follower { Bone = Bone($"sforearm_{side}_a_wj"), Lead = lower },
                },
            };
            return arm.IsWhole ? arm : null;
        }

        /// <summary>
        /// Call after the clip is sampled. <paramref name="ready"/>: the clip leaves the arms free, otherwise the gun is swung with
        /// <paramref name="bone"/> like any weapon. <paramref name="aim"/> is where the barrel looks while <paramref name="fires"/>.
        /// </summary>
        public void Step(LancelotWeapon weapon, bool isGatling, bool ready, bool fires, Vector3 aim, Transform body, Transform bone, float dt, bool visible)
        {
            shown = isGatling ? Gatling() : Of(weapon);
            IsShown = shown != null && (right != null || bone != null);
            kick = Mathf.MoveTowards(kick, 0f, KickFade * dt * Mathf.Max(0.15f, kick));
            spinSpeed = Mathf.MoveTowards(spinSpeed, isGatling && fires ? SpinTop : 0f, SpinUp * dt);
            spin = Mathf.Repeat(spin + spinSpeed * dt, 360f);
            if (!IsShown)
            {
                hold = raise = 0f;
                return;
            }
            ready &= right != null && left != null;
            hold = Mathf.MoveTowards(hold, ready ? 1f : 0f, (ready && fires ? RaiseRate : HoldRate) * dt);
            raise = Mathf.MoveTowards(raise, fires || shown.Heavy ? 1f : 0f, (fires ? RaiseRate : HoldRate * 0.5f) * dt);

            var swungCenter = body.position + Vector3.up;
            var swungTurn = body.rotation;
            if (bone != null)
            {
                bone.GetPositionAndRotation(out swungCenter, out var held);
                swungTurn = held * shown.ToHand;
                swungCenter -= swungTurn * shown.Grip;
            }
            if (hold <= 0f)
            {
                center = swungCenter;
                rotation = swungTurn;
            }
            else
            {
                Vector3 forward = body.forward, side = body.right, up = Vector3.up;
                if (aim.sqrMagnitude < 1e-4f) aim = forward;
                var aimSide = Vector3.Cross(up, aim).normalized;
                var shoulder = right.Upper.position;
                float lift = Mathf.SmoothStep(0f, 1f, raise);
                var lowTurn = Quaternion.LookRotation(forward * 0.55f - side * 0.62f - up * 0.5f, up + forward * 0.25f);
                var highTurn = Quaternion.LookRotation(aim, up) * Quaternion.Euler(-(shown.Heavy ? 2.5f : 7f) * kick, 0f, 0f);
                var lowGrip = shoulder + forward * 0.26f - side * 0.02f - up * 0.46f;
                var highGrip = shown.Heavy
                    ? shoulder + aim * (-0.02f - 0.05f * kick) + aimSide * 0.06f - up * 0.66f
                    : shoulder + aim * (0.34f - 0.09f * kick) - aimSide * 0.05f - up * 0.10f;
                float blend = Mathf.SmoothStep(0f, 1f, hold);
                var turn = Quaternion.Slerp(lowTurn, highTurn, lift);
                var grip = Vector3.Lerp(lowGrip, highGrip, lift);
                rotation = Quaternion.Slerp(swungTurn, turn, blend);
                center = Vector3.Lerp(swungCenter, grip - turn * shown.Grip, blend);

                Vector3 along = rotation * Vector3.forward, over = rotation * Vector3.up, across = rotation * Vector3.right;
                right.Lead(center + rotation * shown.Grip, along - over * 0.35f, over + along * 0.35f, side * 0.6f - up, blend);
                if (shown.Heavy) left.Lead(center + rotation * shown.Fore, -over + across * 0.35f, along, -side - up * 0.2f, blend);
                else left.Lead(center + rotation * shown.Fore, across + along * 0.6f, along - across * 0.6f, -side * 0.5f - up, blend);
            }
            if (!visible) return;
            shown.Body.Draw(center, rotation);
            if (shown.Barrels.IsValid) shown.Barrels.Draw(center, rotation * Quaternion.Euler(0f, 0f, spin));
        }

        /// <summary>For the double: the same gun in the hand of the clip.</summary>
        public static void DrawInHand(LancelotWeapon weapon, Transform bone)
        {
            var gun = Of(weapon);
            if (gun == null || bone == null) return;
            bone.GetPositionAndRotation(out var place, out var held);
            var turn = held * gun.ToHand;
            gun.Body.Draw(place - turn * gun.Grip, turn);
        }

        /// <summary>The thrown rifle turns over in flight.</summary>
        public static void DrawThrown(LancelotWeapon weapon, Vector3 position, Quaternion facing, float elapsed)
        {
            var gun = Of(weapon);
            if (gun == null) return;
            var turn = facing * Quaternion.Euler(0f, elapsed * 1080f, 0f) * Quaternion.Euler(0f, 0f, 90f);
            gun.Body.Draw(position - turn * new Vector3(0f, gun.Muzzle.y, (gun.Muzzle.z + gun.Butt) * 0.5f), turn);
        }

        /// <summary>The painted materials are gone: the guns are put together anew.</summary>
        internal static void Forget()
        {
            models.Clear();
            gatling = null;
        }

        static Model Of(LancelotWeapon weapon)
        {
            if (!LancelotArmory.IsGun(weapon)) return null;
            if (models.TryGetValue(weapon, out var known) && known.Body.IsValid) return known;
            return models[weapon] = weapon == LancelotWeapon.Automatic
                ? new Model { Body = Load("automatic", "Body", "Glow"), Grip = new Vector3(0f, -0.015f, -0.02f), Fore = new Vector3(0f, 0.035f, 0.32f), Muzzle = new Vector3(0f, 0.10f, 0.62f), Shell = new Vector3(0.03f, 0.11f, 0.05f), Butt = -0.34f, ToHand = SwingTurn }
                : new Model { Body = Load("rifle", "Body", "Glow"), Grip = new Vector3(0f, -0.02f, -0.025f), Fore = new Vector3(0f, 0.035f, 0.44f), Muzzle = new Vector3(0f, 0.102f, 1.105f), Shell = new Vector3(0.03f, 0.12f, 0.05f), Butt = -0.47f, ToHand = SwingTurn };
        }

        static Model Gatling()
        {
            if (gatling != null && gatling.Body.IsValid) return gatling;
            return gatling = new Model
            {
                Body = Load("gatling", "Body", "Glow"), Barrels = Load("gatling", "Barrels", "BarrelGlow"), Heavy = true,
                Grip = new Vector3(0f, -0.16f, -0.415f), Fore = new Vector3(0f, 0.225f, -0.05f), Muzzle = new Vector3(0f, 0f, 1.46f), Shell = new Vector3(0.10f, -0.05f, 0.02f), Butt = -0.6f, ToHand = SwingTurn,
            };
        }

        // A swung gun is held by the grip with the barrel along the weapon bone.
        static readonly Quaternion SwingTurn = Quaternion.identity;

        static PropShape Load(string gun, string body, string glow)
        {
            var model = Resources.Load<GameObject>("LancelotGuns/lancelot_" + gun);
            if (model == null) return default;
            Mesh solid = null, lit = null;
            Material[] own = null;
            foreach (var part in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (part.name == glow) lit = part.sharedMesh;
                if (part.name != body) continue;
                solid = part.sharedMesh;
                own = part.GetComponent<MeshRenderer>().sharedMaterials;
            }
            return LancelotPaint.Take(new PropShape(solid, own, null, lit, own), small: true);
        }
    }
}