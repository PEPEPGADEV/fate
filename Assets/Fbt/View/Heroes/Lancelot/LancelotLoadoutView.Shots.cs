using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // The stolen moves that leave the hand: harpoon, wire, revolver.
    internal sealed partial class LancelotLoadoutView
    {
        const float AimStart = 0.12f, AimEnd = 0.34f, AimAfter = 0.32f, AimRate = 0.15f, YankStart = 0.46f, YankHit = 0.62f, FlyRate = 1.4f;

        readonly LancelotLine line = new LancelotLine();
        /// <summary>The world he is drawn from now.</summary>
        Simulation drawn;
        int lastShot = -1;
        Vector3 shotAt;
        float shotTime = float.PositiveInfinity;
        // Seconds for which the arm with the gun stays raised.
        float aimLeft;

        /// <summary>The harpoon or the dagger in flight; the cable is drawn together with him.</summary>
        internal void FlyOnLine(Vector3 position, Quaternion rotation) => line.Fly(position, rotation);

        /// <summary>The bullet is seen by its trail, from the muzzle or from the place of the ricochet.</summary>
        internal void FlyBullet(UnitViews owner, Vector3 position, Quaternion rotation, float elapsed)
        {
            bool isNew = elapsed < shotTime && shotTime > 0.05f;
            shotTime = elapsed;
            if (isNew && (position - shotAt).sqrMagnitude > 9f) shotAt = position; // its beginning was not seen
            if (Vector3.Dot(position - shotAt, rotation * Vector3.forward) <= 0f) return; // still inside the hand
            Fx(owner).Tracer(shotAt, position);
            shotAt = position;
        }

        /// <summary>A throw or a shot. False when the move is not one of these.</summary>
        bool StartShot(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 here, Quaternion facing, bool own, LancelotStyles.Style style)
        {
            switch (ability)
            {
                case LancelotHarpoon _:
                case LancelotWire _:
                    line.Throw(owner.GetUnitModelPrefab(LancelotD.Of(unit)?.TrophyOwnerId ?? -1));
                    Fx(owner).Release(Hand(e, here), facing);
                    PlayStrong(e, style);
                    Shout(e);
                    return true;
                case LancelotRicochet _:
                    shotAt = Muzzle(here, facing);
                    shotTime = 0f;
                    Fx(owner).MuzzleFlash(shotAt, facing);
                    PlayActionClipAt(e, unit, Cut, AimEnd, AimAfter, AimRate, -1f, fade: 0f);
                    PlaySound(e, PickRandomNoRepeat(LancelotStyles.Shots, ref lastShot), 0.95f);
                    if (own) FollowCamera.Shake(6f, 0.12f);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The second half of a throw or a shot, at its place.</summary>
        bool SecondShot(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 at, Vector3 here, Quaternion facing, bool own, in LancelotFx.Look look)
        {
            const float Metre = WorldScale.MetersPerUnit;
            switch (ability)
            {
                case LancelotHarpoon harpoon:
                    float length = Mathf.Max(Vector3.Distance(here, at), harpoon.FlyMinDistance * Metre), flight = length / (harpoon.FlySpeed * Metre);
                    PlayActionClipAt(e, unit, Rush, 0f, flight + 0.12f, FlyRate, -1f, fade: 0.03f);
                    Fx(owner).Lance(here, facing, length, flight, bolt: false, followsHero: true, look);
                    PlaySound(e, LancelotStyles.HarpoonFly, 0.8f);
                    Shout(e);
                    if (own) FollowCamera.Shake(7f, 0.16f);
                    return true;
                case LancelotWire _:
                    line.Pull(VictimAt(drawn, unit, at));
                    PlayActionClipAt(e, unit, Sweep, YankStart, 0.42f, (SweepHit - YankStart) / 0.12f, -1f, fade: 0.03f);
                    Fx(owner).Yank(at, here);
                    PlaySound(e, LancelotStyles.WireYank, 0.8f);
                    Shout(e);
                    if (own) FollowCamera.Shake(6f, 0.14f);
                    return true;
                case LancelotRicochet _:
                    var spot = at + Vector3.up * ShotHeight;
                    Fx(owner).Tracer(shotAt, spot);
                    Fx(owner).Spark(spot);
                    shotAt = spot;
                    shotTime = float.PositiveInfinity;
                    PlaySound(e, LancelotStyles.Ricochet, 0.85f);
                    return true;
                default:
                    return false;
            }
        }

        internal const float ShotHeight = 1.25f;

        void PlantHarpoon(UnitViews owner, Entry e, Vector3 at, bool own)
        {
            Fx(owner).Slam(at, 0.7f);
            PlaySound(e, LancelotStyles.HarpoonPlant, 0.8f);
            if (own) FollowCamera.Shake(5f, 0.12f);
        }

        // Where the clip has the barrel at the shot; the bones may still be a frame behind.
        static Vector3 Muzzle(Vector3 here, Quaternion facing) => here + facing * new Vector3(-0.3f, ShotHeight + 0.05f, 1.3f);

        // The cue carries only a place: the held one is whoever stands closest to it.
        static int VictimAt(Simulation world, Unit unit, Vector3 at)
        {
            int id = -1;
            float best = 9f;
            for (int i = 0; world != null && i < world.Units.Count; i++)
            {
                var other = world.Units[i];
                float d = (WorldScale.ToWorld(other.Position) - at).sqrMagnitude;
                if (other.Id == unit.Id || !other.IsAlive || d >= best) continue;
                best = d;
                id = other.Id;
            }
            return id;
        }

        // While he fights with the copy itself (a cut, a throw) it is in his hand again.
        bool IsWeaponAway(Unit unit) => line.IsOut && !line.IsEmbedded && !(unit?.Casting is LancelotR or LancelotTrophyCut);
    }
}