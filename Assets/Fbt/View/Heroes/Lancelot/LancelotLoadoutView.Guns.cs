using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // T: the automatic, the rifle and the gatling.
    internal sealed partial class LancelotLoadoutView
    {
        const float SightAfter = 0.35f, AimMemory = 0.12f, RecoilPose = 0.12f, LaserWidth = 0.035f;

        readonly LancelotGunHold gun = new LancelotGunHold();
        // Seconds for which the gun stays at the shoulder after a shot, and for which the last bullet decides where it looks.
        float sightLeft, bulletAimLeft, gunHaze;
        Vector3 bulletAim;
        // The gun leaves his hands with the last bullet, so the place of the muzzle outlives it for a moment.
        const float FromBarrel = 0.35f, JoinsLine = 5f;
        Vector3 muzzleAt;
        float muzzleAge = float.PositiveInfinity;
        bool gatlingRuns;
        // The gun in his hands at the last frame.
        LancelotWeapon gunOut;
        // Bullets of this stream already heard.
        const int GatlingPiece = 4;
        int heard;

        static bool IsGunMove(Ability ability) => ability is LancelotArmory or LancelotGunfire or LancelotSlideFire or LancelotPierceShot or LancelotRecoil;

        /// <summary>The windup of a gun: the legs keep their clip, the arms belong to <see cref="LancelotGunHold"/>.</summary>
        bool WindUpGun(UnitViews owner, Entry e, Unit unit, Ability ability, float cast)
        {
            if (IsGunMove(ability)) heard = 0;
            switch (ability)
            {
                case LancelotArmory _:
                    PlayActionClipAt(e, unit, Reach, ReachStart, cast + 0.05f, (ReachEnd - ReachStart) / cast, -1f, fade: 0.05f);
                    return true;
                case LancelotGatling _:
                    Fx(owner).Take(Hand(e, e.Transform.position), e.Transform.position - e.Transform.forward * 0.5f + Vector3.up);
                    PlaySound(e, LancelotStyles.GatlingSpin, 0.8f);
                    return true;
                case LancelotFog _: return true;
                default:
                    if (!IsGunMove(ability)) return false;
                    sightLeft = Mathf.Max(sightLeft, cast + SightAfter);
                    return true;
            }
        }

        /// <summary>A cue of the guns. False when it is not one of these.</summary>
        bool GunCue(UnitViews owner, Entry e, Unit unit, Ability ability, int cue, Vector3 at, Vector3 here, Quaternion facing, bool own)
        {
            if (!IsGunMove(ability)) return false;
            var effects = Fx(owner);
            bool heavy = ability is LancelotGatling;
            switch (cue)
            {
                case LancelotCues.Drawn:
                    effects.Take(Hand(e, here), here - facing * Vector3.forward * 0.5f + Vector3.up * 1.2f);
                    PlaySound(e, LancelotStyles.GunDraw, 0.9f);
                    sightLeft = 0.25f;
                    return true;
                case LancelotCues.Shot:
                    bulletAim = Flat(at - here, facing * Vector3.forward);
                    bulletAimLeft = AimMemory;
                    sightLeft = SightAfter;
                    gun.Kick(heavy ? 0.45f : 0.55f);
                    effects.Burst(gun.IsShown ? gun.Muzzle : Muzzle(here, facing), bulletAim, heavy ? 1.5f : 1f);
                    if (gun.IsShown) effects.Shell(gun.Shell, Vector3.Cross(Vector3.up, bulletAim));
                    if (heavy)
                    {
                        // One recording of the whole stream in pieces of four bullets, so it ends together with the fire.
                        if (heard % GatlingPiece == 0) PlaySound(e, LancelotStyles.GatlingFire[heard / GatlingPiece % LancelotStyles.GatlingFire.Length], 1f);
                    }
                    else if (!(ability is LancelotMagazine) || heard % 2 == 0) PlaySound(e, PickRandomNoRepeat(LancelotStyles.AutoShots, ref lastShot), 0.8f);
                    heard++;
                    if (own) FollowCamera.Shake(heavy ? 4f : 2.5f, 0.07f);
                    return true;
                case LancelotCues.Start when ability is LancelotSlideFire slide:
                    sightLeft = slide.Shots * slide.ShotGap + SightAfter;
                    bool toRight = unit.Dash == null || Vector3.Dot(WorldScale.ToWorld(unit.Dash.Destination) - here, facing * Vector3.right) >= 0f;
                    float run = slide.Distance / Mathf.Max(1f, slide.Speed);
                    PlayActionClipAt(e, unit, toRight ? "step_r" : "step_l", 0.05f, run + 0.15f, 1.6f, -1f, fade: 0.03f);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.7f);
                    return true;
                case LancelotCues.Start when ability is LancelotPierceShot:
                    shotAt = gun.IsShown ? gun.Muzzle : Muzzle(here, facing);
                    shotTime = 0f;
                    RifleShot(effects, e, facing, own);
                    return true;
                case LancelotCues.Start when ability is LancelotRecoil recoil:
                    RifleShot(effects, e, facing, own);
                    effects.Scatter(gun.IsShown ? gun.Muzzle : Muzzle(here, facing), facing, recoil.Reach * WorldScale.MetersPerUnit, recoil.Angle);
                    PlayActionClipAt(e, unit, OpenPose, RecoilPose, recoil.Distance / Mathf.Max(1f, recoil.Speed) + 0.2f, 1f, -1f, fade: 0.03f);
                    return true;
                case LancelotCues.Start:
                    if (heavy) Shout(e);
                    return true;
                case LancelotCues.Hit:
                    bool rifle = ability is LancelotPierceShot or LancelotRecoil;
                    var chest = at + Vector3.up * ShotHeight;
                    if (rifle) effects.Hit(at, Flat(at - here, facing * Vector3.forward), 1.3f, new LancelotFx.Look(LancelotBlow.Pierce, 1.2f));
                    else effects.Prick(chest, Flat(at - here, facing * Vector3.forward));
                    PlaySound(e, PickRandomNoRepeat(LancelotStyles.Bullets, ref lastHit), rifle ? 1f : 0.6f);
                    if (own) FollowCamera.Shake(rifle ? 8f : 2f, rifle ? 0.16f : 0.06f);
                    return true;
                case LancelotCues.WeaponExpired:
                    effects.Crumble(gun.IsShown ? gun.PointAlong(0.4f) : Hand(e, here));
                    PlaySound(e, LancelotStyles.GatlingStop, 0.8f);
                    return true;
                default:
                    return false;
            }
        }

        void RifleShot(LancelotFx effects, Entry e, Quaternion facing, bool own)
        {
            sightLeft = SightAfter;
            var muzzle = gun.IsShown ? gun.Muzzle : Muzzle(e.Transform.position, facing);
            effects.MuzzleFlash(muzzle, facing);
            effects.Burst(muzzle, facing * Vector3.forward, 2.2f);
            if (gun.IsShown) effects.Shell(gun.Shell, facing * Vector3.right);
            gun.Kick(1.4f);
            PlaySound(e, PickRandomNoRepeat(LancelotStyles.RifleShots, ref lastShot), 1f);
            if (own) FollowCamera.Shake(11f, 0.18f);
        }

        /// <summary>One of many bullets in flight: a short burning thread, remembered by nobody.</summary>
        internal void FlyStream(UnitViews owner, Vector3 position, Quaternion rotation, float elapsed, bool heavy)
        {
            var forward = rotation * Vector3.forward;
            float length = Mathf.Min(heavy ? 2.4f : 1.7f, elapsed * 30f);
            // The simulation fires from the middle of him, the eye wants the barrel: the thread begins at the muzzle and joins the true line on the way.
            if (elapsed < FromBarrel && muzzleAge < FromBarrel)
            {
                var toMuzzle = muzzleAt - position;
                float passed = -Vector3.Dot(toMuzzle, forward);
                if (passed <= 0f) return; // still inside the barrel
                var side = toMuzzle + forward * passed;
                length = Mathf.Min(length, passed);
                var tail = position - forward * length + side * Mathf.Clamp01(1f - (passed - length) / JoinsLine);
                position += side * Mathf.Clamp01(1f - passed / JoinsLine);
                forward = position - tail;
                length = forward.magnitude;
                if (length < 1e-3f) return;
                forward /= length;
            }
            OpenFx(owner).Streak(position, forward, length, heavy ? 1.5f : 1f, owner.wasWorldPaused ? 0f : Time.deltaTime);
        }

        // Right after the clip is sampled, before anything asks where his hands are.
        void StepGuns(UnitViews owner, Entry e, Unit unit, LancelotWeapon weapon, float dt, bool visible)
        {
            sightLeft = Mathf.Max(0f, sightLeft - dt);
            bulletAimLeft = Mathf.Max(0f, bulletAimLeft - dt);
            bool has = unit != null && unit.IsAlive && LancelotArmory.IsGun(weapon) && LancelotMadness.FormOf(unit) == null;
            bool gatling = has && unit.Casting is LancelotGatling;
            if (has) gun.Bind(e.Animation != null ? e.Animation.transform : e.Transform);
            // The magazine is empty: the automatic falls apart in his hand. The gatling says so itself.
            if (gunOut != LancelotWeapon.None && !has && visible && !gatlingRuns && unit != null && unit.IsAlive && !(gunOut == LancelotWeapon.Rifle && LancelotR.Of(unit)?.FlyingWeapon == LancelotWeapon.Rifle)) Fx(owner).Crumble(gun.PointAlong(0.5f));
            gunOut = has ? weapon : LancelotWeapon.None;
            gatlingRuns = gatling;
            bool free = e.Clip == "stand" || e.Clip == "walk" || e.Clip == "step_l" || e.Clip == "step_r" || e.Clip == OpenPose;
            bool fires = has && (sightLeft > 0f || unit.Casting is LancelotGunfire or LancelotPierceShot);
            gun.Step(has ? weapon : LancelotWeapon.None, gatling, free && !(unit?.IsStunned ?? false), fires, bulletAimLeft > 0f ? bulletAim : e.Transform.forward, e.Transform, hands.Pole, dt, visible);
            muzzleAge += dt;
            if (gun.IsShown)
            {
                muzzleAt = gun.Muzzle;
                muzzleAge = 0f;
            }
            if (!has || !visible) return;
            if (gun.IsShown && unit.Casting is LancelotPierceShot shot && unit.CastRemaining > 0f)
                Fx(owner).Laser(gun.Muzzle, e.Transform.forward, shot.Distance * WorldScale.MetersPerUnit, LaserWidth * Mathf.Lerp(2.2f, 0.8f, unit.CastRemaining / Mathf.Max(0.05f, shot.CastTime)));
            for (gunHaze -= dt; gunHaze <= 0f; gunHaze += gatling ? 0.03f : 0.06f)
            {
                var puff = gun.PointAlong(Random.value);
                Fx(owner).Haze(puff, gatling ? 0.26f : 0.16f);
                if (Random.value < 0.3f) Fx(owner).Veins(puff, 1);
            }
        }
    }
}