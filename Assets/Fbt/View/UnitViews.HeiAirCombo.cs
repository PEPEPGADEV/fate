using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly float[] HeiAirSlashRolls = { -32f, 34f, -24f, 38f };
        static readonly float[] HeiAirSlashPitches = { 14f, -12f, -16f, 18f };
        readonly Dictionary<int, Vector3> heiLastAirSlashCorner = new Dictionary<int, Vector3>(4);

        void ClearHeiAirComboFx() => heiLastAirSlashCorner.Clear();

        Vector3 ResolveHeiWAnchorWorld(HeiW w, Vector3 fallback)
        {
            if (w == null) return fallback;
            if (w.AnchorUnitId >= 0)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var ally = entries[i];
                    if (ally.CurrentUnit != null && ally.CurrentUnit.Id == w.AnchorUnitId
                        && ally.CurrentUnit.IsAlive && ally.Transform != null
                        && ally.Transform.gameObject.activeInHierarchy
                        && !ally.HiddenByFog && !ally.MeshHidden)
                    {
                        return ally.Transform.position + Vector3.up * 1.05f;
                    }
                }
            }
            return new Vector3(w.AnchorXY.X, w.AnchorZ, w.AnchorXY.Y) * WorldScale.MetersPerUnit;
        }

        void HandleHeiWAirComboCue(HeiLoadoutView hv, Entry e, Unit unit, HeiW w, in SimEvent ev, bool own, bool hidden)
        {
            bool spotVisible = own || !hidden || IsPointVisible(ev.Position);

            if (ev.SecondaryId == HeiW.CueAirGrab)
            {
                heiLastAirSlashCorner.Remove(unit.Id);
                Vector3 grabGround = WorldScale.ToWorld(ev.Position);
                Vector3 grabW = grabGround + Vector3.up * 1.10f;
                hv.DashAfterimageRemaining = 0.20f;
                hv.NextDashAfterimageIn = 0.04f;

                if (spotVisible)
                {
                    Vector3 carryDir = new Vector3(w.AirComboCarryDir.X, 0f, w.AirComboCarryDir.Y);
                    SpawnHeiQElectricSnap(grabW, scale: 1.05f, duration: 0.22f);
                    SpawnHeiDustPuff(grabGround, carryDir, isTakeoff: true);

                    if (EnsureHeiShadowAssets())
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float a = (i / 3f) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            Vector3 pos = grabGround + radial * Random.Range(0.20f, 0.48f) + Vector3.up * Random.Range(0.45f, 1.05f);
                            Vector3 vel = radial * Random.Range(1.0f, 2.2f) + Vector3.up * Random.Range(1.8f, 3.2f);
                            SpawnHeiShadowWisp(pos, vel, scale: Random.Range(0.42f, 0.66f), duration: 0.24f, intensity: 0.72f);
                        }
                    }

                    if (!hidden && e?.ModelPrefab != null && e.Transform != null)
                    {
                        SpawnIkkiAfterimage(
                            e.ModelPrefab,
                            e.Transform.position,
                            e.Transform.rotation,
                            "spell_2",
                            0f,
                            ownerEntryIndex: entries.IndexOf(e),
                            timeScale: unit.TimeScale,
                            animRate: 0f,
                            freezeDuration: 0f,
                            startAlpha: 0.72f,
                            fadeDelay: 0.02f,
                            fadeDuration: 0.26f,
                            tint: HeiShadowAfterimageTint,
                            glow: HeiShadowAfterimageGlow);
                    }
                }

                PlayHeiCueSfx(e, hv, unit, hidden, grabW, HeiSfxChannel.BladeSlash, "Billy/Knives/knife_backstab_metal", 0.64f, allowPositionalWhenHidden: spotVisible);
                PlayHeiCueSfx(e, hv, unit, hidden, grabW, HeiSfxChannel.CableMotion, "Vespa/vespa_w_dash", 0.50f, allowPositionalWhenHidden: spotVisible);
                if (own && !hidden) FollowCamera.Shake(2.0f, 0.08f);
                return;
            }

            if (ev.SecondaryId == HeiW.CueAirToss)
            {
                heiLastAirSlashCorner.Remove(unit.Id);
                Vector3 airCenter = ComputeHeiAirComboCenter(w, ev.Position, out _);

                if (!hidden && PlayFromStart(e, "spell_4", 1.8f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.03f))
                {
                    e.ActionRemaining = 0.15f;
                    e.PlayOutRate = 1.8f;
                }

                if (spotVisible)
                {
                    SpawnHeiQElectricSnap(airCenter, scale: 1.15f, duration: 0.22f);
                    SpawnHeiBlinkTrace(airCenter - Vector3.up * 0.70f, airCenter + Vector3.up * 1.40f, duration: 0.18f);

                    if (EnsureHeiShadowAssets())
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            float a = (i / 4f) * Mathf.PI * 2f + Random.Range(-0.30f, 0.30f);
                            Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            Vector3 pos = airCenter + radial * Random.Range(0.18f, 0.45f) + Vector3.up * Random.Range(-0.35f, 0.15f);
                            Vector3 vel = radial * Random.Range(1.2f, 2.4f) + Vector3.up * Random.Range(2.8f, 4.6f);
                            SpawnHeiShadowWisp(pos, vel, scale: Random.Range(0.44f, 0.72f), duration: 0.26f, intensity: 0.82f);
                        }
                    }
                }

                PlayHeiCueSfx(e, hv, unit, hidden, airCenter, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_toss_flick", 0.62f, allowPositionalWhenHidden: spotVisible);
                if (own && !hidden) FollowCamera.Shake(1.4f, 0.06f);
                return;
            }

            if (ev.SecondaryId >= HeiW.CueAirSlashBase && ev.SecondaryId < HeiW.CueAirSlashBase + 8)
            {
                int slashIdx = ev.SecondaryId - HeiW.CueAirSlashBase;
                Vector3 airCenter = ComputeHeiAirComboCenter(w, ev.Position, out _);

                string slashClip = (slashIdx & 1) == 0 ? "attack_1" : "attack_2";
                if (!hidden && PlayFromStart(e, slashClip, 1.75f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.02f))
                {
                    e.ActionRemaining = 0.14f;
                    e.PlayOutRate = 1.75f;
                }

                if (spotVisible)
                    SpawnHeiAirComboSlashFx(e, unit, w, airCenter, slashIdx, slashClip);

                PlayHeiCueSfxVariant(e, hv, unit, hidden, airCenter, HeiSfxChannel.BladeSlash, PickHeiStormSlashClip, 0.68f, allowPositionalWhenHidden: spotVisible);
                PlayHeiCueSfxVariant(e, hv, unit, hidden, airCenter, HeiSfxChannel.BladePlant, PickHeiBladeHitClip, 0.54f, cooldownSec: 0.055f, allowPositionalWhenHidden: spotVisible);
                if (own && !hidden) FollowCamera.Shake(1.5f, 0.06f);
                return;
            }

            if (ev.SecondaryId == HeiW.CueAirSlamStart)
            {
                heiLastAirSlashCorner.Remove(unit.Id);
                Vector3 airCenter = ComputeHeiAirComboCenter(w, ev.Position, out float vGround);
                hv.DashAfterimageRemaining = 0.40f;
                hv.NextDashAfterimageIn = 0.04f;

                if (spotVisible)
                {
                    SpawnHeiQElectricSnap(airCenter, scale: 1.25f, duration: 0.24f);
                    Vector3 plungeGround = new Vector3(airCenter.x, vGround + 0.15f, airCenter.z);
                    SpawnHeiBlinkTrace(airCenter + Vector3.up * 0.40f, plungeGround, duration: 0.26f);
                }

                PlayHeiCueSfx(e, hv, unit, hidden, airCenter, HeiSfxChannel.CableMotion, "MetalBat/Sfx/mb_sfx_dash_wind", 0.62f, allowPositionalWhenHidden: spotVisible);
                if (own && !hidden) FollowCamera.Shake(1.8f, 0.07f);
            }
        }

        static Vector3 ComputeHeiAirComboCenter(HeiW w, System.Numerics.Vector2 simPos, out float vGround)
        {
            float wx = simPos.X * WorldScale.MetersPerUnit;
            float wz = simPos.Y * WorldScale.MetersPerUnit;
            vGround = WorldScale.GroundY(wx, wz);
            float vY = Mathf.Max(vGround + 1.0f, w.AirComboTargetZ * WorldScale.MetersPerUnit + 0.95f);
            return new Vector3(wx, vY, wz);
        }

        void SpawnHeiAirComboSlashFx(Entry e, Unit unit, HeiW w, Vector3 airCenter, int slashIdx, string slashClip)
        {
            float m = WorldScale.MetersPerUnit;
            float hx = unit.Position.X * m;
            float hz = unit.Position.Y * m;
            float hy = Mathf.Max(WorldScale.GroundY(hx, hz), w.CurZ * m);
            Vector3 ghostPos = new Vector3(hx, hy, hz);
            Vector3 heiWorld = new Vector3(hx, hy + 0.95f, hz);

            Vector3 toVictim3D = airCenter - heiWorld;
            Vector3 flatDir = new Vector3(toVictim3D.x, 0f, toVictim3D.z);
            if (flatDir.sqrMagnitude < 1e-4f)
                flatDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            if (flatDir.sqrMagnitude < 1e-4f)
                flatDir = Vector3.forward;
            else
                flatDir.Normalize();

            Vector3 strikeDir = toVictim3D.sqrMagnitude > 1e-4f ? toVictim3D.normalized : flatDir;
            Vector3 side = Vector3.Cross(Vector3.up, flatDir).normalized;
            Quaternion strikeRot = Quaternion.LookRotation(flatDir, Vector3.up);

            bool flip = (slashIdx & 1) != 0;
            float roll = HeiAirSlashRolls[slashIdx % HeiAirSlashRolls.Length];
            float pitch = HeiAirSlashPitches[slashIdx % HeiAirSlashPitches.Length];

            // 1) Electric lightning-blink chords weaving a mid-air star: previous corner -> victim chest -> through-cut!
            if (slashIdx > 0 && heiLastAirSlashCorner.TryGetValue(unit.Id, out Vector3 prevCorner))
                SpawnHeiBlinkTrace(prevCorner, airCenter, duration: 0.16f);
            SpawnHeiBlinkTrace(heiWorld, airCenter + strikeDir * 1.45f, duration: 0.15f);
            heiLastAirSlashCorner[unit.Id] = heiWorld;

            // 2) Crossed 3D obsidian-cyan crescent slashes & ink shards in mid-air.
            if (EnsureHeiShadowAssets())
            {
                Vector3 slashPivot = airCenter - flatDir * 0.92f;
                SpawnHeiShadowSlash(slashPivot, strikeRot * Quaternion.Euler(pitch, 0f, roll),
                    radius: 1.88f, duration: 0.26f, delay: 0f, intensity: 1.22f, flipX: flip);
                SpawnHeiShadowSlash(slashPivot + flatDir * 0.12f, strikeRot * Quaternion.Euler(-pitch * 0.65f, 0f, -roll * 0.82f),
                    radius: 1.42f, duration: 0.21f, delay: 0.024f, intensity: 0.96f, flipX: !flip);

                for (int i = 0; i < 4; i++)
                {
                    Vector3 dir = (strikeDir * Random.Range(0.95f, 1.40f)
                        + side * Random.Range(-0.55f, 0.55f)
                        + Vector3.up * Random.Range(-0.32f, 0.36f)).normalized;
                    Vector3 pos = airCenter + side * Random.Range(-0.22f, 0.22f) + Vector3.up * Random.Range(-0.18f, 0.18f);
                    SpawnHeiShadowShard(pos, dir * Random.Range(5.0f, 8.2f),
                        length: Random.Range(0.55f, 0.96f), width: Random.Range(0.10f, 0.18f),
                        duration: Random.Range(0.16f, 0.24f), intensity: 1.02f);
                }
            }

            // 3) Pitch-black reality-cut rift + cold ice-cyan blade glint (zhanji-blue-shu.mdx).
            Quaternion crossRot = Quaternion.LookRotation(side, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            var darkCut = SpawnTimed(AbilityVisual.HeiEShadowCutFx, unit, -1, null, 0.28f, airCenter, crossRot, destroyImmediate: true);
            if (darkCut != null)
            {
                darkCut.SetUniformScale(0.46f);
                darkCut.BindClock(unit.Id, 1.50f);
            }
            var razor = SpawnTimed(AbilityVisual.HeiERazorCutFx, unit, -1, null, 0.18f, airCenter, crossRot, destroyImmediate: true);
            if (razor != null)
            {
                razor.SetUniformScale(0.28f);
                razor.BindClock(unit.Id, 1.80f);
            }

            // 4) Pinpoint mid-air electric snap & blue lightning starburst.
            SpawnHeiQElectricSnap(airCenter, scale: 0.95f, duration: 0.20f);
            const float burstScale = 0.44f;
            var burst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.22f,
                airCenter - Vector3.up * (HeiQHitBurstNativeY * burstScale),
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), destroyImmediate: true);
            if (burst != null)
            {
                burst.SetUniformScale(burstScale);
                burst.BindClock(unit.Id, 1.65f);
                burst.Mdx?.Step(0.07f);
            }

            // 5) Fleeting obsidian shadow afterimage at Hei's airborne blink corner.
            if (e?.ModelPrefab != null)
            {
                SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    ghostPos,
                    strikeRot,
                    slashClip,
                    0.05f,
                    ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale,
                    animRate: 1.75f,
                    freezeDuration: 0.14f,
                    startAlpha: 0.66f,
                    fadeDelay: 0.03f,
                    fadeDuration: 0.22f,
                    tint: HeiShadowAfterimageTint,
                    glow: new Color(0.12f, 0.52f, 0.90f, 0.72f));
            }
        }

        static void ApplyHeiAirDaggerThrowPose(HeiPoseRig rig, Quaternion bodyTiltQ, Vector3 rRight, Vector3 rUp)
        {
            if (rig == null) return;
            Vector3 rolledRight = bodyTiltQ * rRight;
            Vector3 rolledUp = bodyTiltQ * rUp;
            float throwEnv = rig.AirDaggerThrowElapsed < 0.24f
                ? Mathf.Sin(Mathf.Clamp01(rig.AirDaggerThrowElapsed / 0.24f) * Mathf.PI)
                : 0f;
            float flutterA = Mathf.Sin(rig.AirTime * 7.5f);
            float flutterB = Mathf.Cos(rig.AirTime * 6.0f);

            RotateBoneInWorldAxis(rig.LThigh, rolledRight, -34f + 4f * flutterA - 6f * rig.AirDaggerThrowSide * throwEnv);
            RotateBoneInWorldAxis(rig.LCalf, rolledRight, 56f + 4f * flutterB);
            RotateBoneInWorldAxis(rig.RThigh, rolledRight, -14f - 4f * flutterA + 6f * rig.AirDaggerThrowSide * throwEnv);
            RotateBoneInWorldAxis(rig.RCalf, rolledRight, 42f - 4f * flutterB);

            RotateBoneInWorldAxis(rig.Spine, rolledUp, 8f * rig.AirDaggerThrowSide * throwEnv);
            RotateBoneInWorldAxis(rig.Spine, rolledRight, 7f);
            RotateBoneInWorldAxis(rig.Spine1, rolledUp, 14f * rig.AirDaggerThrowSide * throwEnv);
            RotateBoneInWorldAxis(rig.Spine1, rolledRight, 9f);
            RotateBoneInWorldAxis(rig.Head, rolledUp, -10f * rig.AirDaggerThrowSide * throwEnv);
            RotateBoneInWorldAxis(rig.Head, rolledRight, 10f);

            rig.CoatWind = Mathf.Max(rig.CoatWind, 0.78f);
        }

        void TriggerHeiAirDaggerThrowAnim(Entry e, HeiLoadoutView hv, Unit unit)
        {
            if (e == null || hv == null || unit == null) return;
            EnsureHeiPoseBones(e, hv);
            var rig = hv.PoseRig;
            if (rig != null)
            {
                rig.AirDaggerThrowSide = rig.AirDaggerThrowSide >= 0f ? -1f : 1f;
                rig.AirDaggerThrowElapsed = 0f;
                rig.CoatWind = Mathf.Max(rig.CoatWind, 0.85f);
            }

            string clip = null;
            if (e.Animation != null)
            {
                string preferred = rig != null && rig.AirDaggerThrowSide > 0f ? "attack_1" : "attack_2";
                clip = ResolveClip(e.Animation, preferred) ?? ResolveClip(e.Animation, "attack_1");
                if (clip != null && PlayFromStart(e, clip, 2.65f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.025f))
                {
                    e.ActionBaseRate = 2.65f;
                    e.ActionRemaining = 0.24f;
                    e.PlayOutRate = -1f;
                }
            }

            Transform hand = (rig != null && rig.AirDaggerThrowSide > 0f ? hv.HandBone : hv.LeftHandBone) ?? hv.HandBone;
            Vector3 handPos = hand != null
                ? hand.position
                : (e.Transform != null ? e.Transform.position + Vector3.up * 1.05f : WorldScale.ToWorld(unit.Position) + Vector3.up * 1.05f);
            SpawnHeiQElectricSnap(handPos, scale: 0.44f, duration: 0.13f, steelRicochet: true);

            var w = HeiW.Of(unit);
            if (w != null && (w.DaggerVolleyThrown <= 1 || w.DaggerVolleyThrown >= w.DaggerDiveCount)
                && !e.HiddenByFog && !e.MeshHidden && e.ModelPrefab != null && e.Transform != null)
            {
                float snapBank = hv.BankAngle;
                float snapPitch = hv.PitchAngle;
                SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    e.Transform.position,
                    e.Transform.rotation,
                    clip ?? "attack_1",
                    0.05f,
                    ownerEntryIndex: entries.IndexOf(e),
                    timeScale: unit.TimeScale,
                    animRate: 0f,
                    freezeDuration: 0f,
                    startAlpha: 0.44f,
                    fadeDelay: 0.02f,
                    fadeDuration: 0.22f,
                    tint: HeiShadowAfterimageTint,
                    glow: HeiShadowAfterimageGlow,
                    postSamplePose: cloneRoot =>
                    {
                        var bip = FindTransformByName(cloneRoot, "Bip01");
                        if (bip != null)
                        {
                            RotateBoneInWorldAxis(bip, cloneRoot.forward, snapBank);
                            RotateBoneInWorldAxis(bip, cloneRoot.right, snapPitch);
                        }
                    });
            }
        }

        void HandleHeiWDaggerDiveCue(HeiLoadoutView hv, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.SecondaryId == HeiW.CueDaggerVolley)
            {
                if (!hidden && e?.Transform != null)
                {
                    Vector3 handPos = hv?.HandBone != null ? hv.HandBone.position : e.Transform.position + Vector3.up * 1.05f;
                    SpawnHeiQElectricSnap(handPos, scale: 1.05f, duration: 0.20f);
                    PlayHeiCueSfx(e, hv, unit, hidden, handPos, HeiSfxChannel.CableMotion, "Billy/Knives/bknife_spin02", 0.38f, allowPositionalWhenHidden: false);
                }
                return;
            }

            if (ev.SecondaryId == HeiW.CueDaggerBlink)
            {
                bool spotVis = own || IsPointVisible(ev.Position);
                if (!hidden || spotVis)
                {
                    Vector3 blinkGround = WorldScale.ToWorld(ev.Position);
                    Vector3 blinkPos = blinkGround + Vector3.up * 1.4f;
                    SpawnHeiQElectricSnap(blinkPos, scale: 1.15f, duration: 0.22f);
                    TriggerHeiShadowDeparture(e, unit, blinkGround);
                    PlayHeiCueSfx(e, hv, unit, hidden, blinkPos, HeiSfxChannel.BlinkStep, "MetalBat/Sfx/mb_sfx_blink", 0.58f, allowPositionalWhenHidden: spotVis);
                }
                return;
            }

            if (ev.SecondaryId == HeiW.CueElectricSlamLand)
            {
                hv.DashAfterimageRemaining = 0f;
                Vector3 ground = WorldScale.ToWorld(ev.Position);
                if (own || !hidden || IsPointVisible(ev.Position))
                {
                    Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    SpawnHeiComboPropBolt(ground + Vector3.up * 8.5f, -1, ground + Vector3.up * 0.12f);

                    var crack = SpawnTimed(AbilityVisual.HeiWSlamCrackFx, unit, -1, null, 0.95f,
                        ground + Vector3.up * 0.05f, randYaw, destroyImmediate: false);
                    if (crack != null) { crack.SetUniformScale(0.58f); crack.BindClock(unit.Id, 1.30f); }

                    var ring = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.46f,
                        ground + Vector3.up * 0.14f, randYaw, destroyImmediate: true);
                    if (ring != null) { ring.SetUniformScale(0.56f); ring.SetTint(HeiComboCyanTint); ring.BindClock(unit.Id, 1.40f); }

                    var burst = SpawnTimed(AbilityVisual.HeiTBlueBurstFx, unit, -1, null, 0.42f,
                        ground + Vector3.up * 0.85f, randYaw, destroyImmediate: true);
                    if (burst != null) { burst.SetUniformScale(0.52f); burst.BindClock(unit.Id, 1.40f); }

                    var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.40f,
                        ground + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
                    if (discharge != null) { discharge.SetUniformScale(0.60f); discharge.BindClock(unit.Id, 1.45f); discharge.Mdx?.Step(0.05f); }

                    SpawnHeiQElectricSnap(ground + Vector3.up * 0.9f, scale: 1.48f, duration: 0.30f);

                    if (HeiDaggerNetwork.Of(unit) is HeiDaggerNetwork net)
                    {
                        var daggers = net.Daggers;
                        const float arcRangeSq = 480f * 480f;
                        Vector3 arcFrom = ground + Vector3.up * 0.55f;
                        for (int i = 0; i < daggers.Count; i++)
                        {
                            var dPos = daggers[i].Position;
                            if (System.Numerics.Vector2.DistanceSquared(ev.Position, dPos) > arcRangeSq) continue;
                            SpawnHeiComboPropBolt(arcFrom, -1, WorldScale.ToWorld(dPos) + Vector3.up * HeiDaggerNetHiltHeight);
                        }
                    }

                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.HeavyImpact, "MetalBat/Sfx/mb_sfx_slam_crash", 0.76f, allowPositionalWhenHidden: true);
                    PlayHeiCueSfx(e, hv, unit, hidden, ground, HeiSfxChannel.ElectricShock, "Zenitsu/zenitsu_e_drop", 0.62f, allowPositionalWhenHidden: true);
                }
                if (!hidden) PlayHeiSlamLandingAnim(e, unit, 0.26f);
                if (own && !hidden) FollowCamera.Shake(3.8f, 0.16f);
            }
        }

        const float HeiRunThrowDuration = 0.36f;

        sealed class HeiRunThrowRig
        {
            public float Elapsed = 99f;
            public float LastUnitSpeed;
            public bool Toggle;
            public bool WasPendingGroundSwing;
            public bool StartedFromSwing;
            public bool Released;
            public Vector3 AimWorldDir = Vector3.forward;
        }

        static void StopHeiRunThrowAnim(HeiLoadoutView hv)
        {
            var rt = hv?.RunThrowRig;
            if (rt == null) return;
            rt.Elapsed = 99f;
            rt.StartedFromSwing = false;
            rt.Released = false;
        }

        static Vector3 ResolveHeiGroundThrowAimDir(Simulation drawnWorld, Entry e, Unit unit)
        {
            var net = HeiDaggerNetwork.Of(unit);
            if (net != null && net.PendingGroundThrow)
            {
                var d = net.PendingThrowPoint - unit.Position;
                if (d.LengthSquared() > 16f)
                    return new Vector3(d.X, 0f, d.Y).normalized;
            }
            if (drawnWorld != null && net != null)
            {
                int netIdx = IndexOfAbility(unit, net);
                if (netIdx >= 0)
                {
                    var projs = drawnWorld.Projectiles;
                    Projectile newest = null;
                    for (int i = projs.Count - 1; i >= 0; i--)
                    {
                        var p = projs[i];
                        if (p.SourceId == unit.Id && p.AbilityIndex == netIdx && (newest == null || p.Id > newest.Id))
                            newest = p;
                    }
                    if (newest != null && newest.Direction.LengthSquared() > 1e-4f)
                        return new Vector3(newest.Direction.X, 0f, newest.Direction.Y).normalized;
                }
            }
            if (e?.Transform != null)
            {
                Vector3 fwd = e.Transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 1e-4f) return fwd.normalized;
            }
            return Vector3.forward;
        }

        static void TriggerHeiGroundDaggerThrowAnim(
            Simulation drawnWorld, Entry e, HeiLoadoutView hv, Unit unit, bool fromSwing, float standDuration, bool forceRestart)
        {
            if (e?.Animation == null || hv == null || unit == null || !unit.IsAlive || unit.Casting != null || unit.Dash != null)
                return;
            hv.RunThrowRig ??= new HeiRunThrowRig();
            var rt = hv.RunThrowRig;
            bool moving = unit.MoveTarget.HasValue || rt.LastUnitSpeed > RunThreshold;
            if (!moving)
            {
                if (!forceRestart && rt.Elapsed < HeiRunThrowDuration)
                {
                    if (!fromSwing) rt.Released = true;
                    return;
                }
                StopHeiRunThrowAnim(hv);
                PlayHeiDaggerThrowAnim(e, unit, fromSwing ? 0.04f : 0.08f, standDuration, forceRestart);
                return;
            }

            if (!fromSwing) rt.Released = true;
            Vector3 aimDir = ResolveHeiGroundThrowAimDir(drawnWorld, e, unit);
            if (!forceRestart && rt.Elapsed < (fromSwing ? 0.08f : 0.24f))
            {
                if (fromSwing) rt.AimWorldDir = aimDir;
                return;
            }

            EnsureHeiPoseBones(e, hv);
            rt.Toggle = !rt.Toggle;
            rt.AimWorldDir = aimDir;
            rt.StartedFromSwing = fromSwing;
            rt.Released = !fromSwing;
            // When triggered from swing start, run full 0.14s windup into release; if Cue arrived without swing, jump straight into whip-release.
            rt.Elapsed = fromSwing ? 0f : 0.065f;
            if (e.Clip == "attack_1" || e.Clip == "attack_2")
            {
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
            }
        }

        void StepHeiRunThrowAnim(Entry e, HeiLoadoutView hv, Unit unit, bool hidden, float unitSpeed)
        {
            if (hv == null) return;
            hv.RunThrowRig ??= new HeiRunThrowRig();
            var rt = hv.RunThrowRig;
            rt.LastUnitSpeed = unitSpeed;
            if (rt.Elapsed >= HeiRunThrowDuration) return;

            var w = HeiW.Of(unit);
            bool blocked = unit == null || !unit.IsAlive || hidden || unit.Casting != null || unit.Dash != null || unit.IsStunned
                || (w != null && (w.IsAirborne || w.TowSpinActive || w.IsGroundSpinning));
            if (blocked)
            {
                StopHeiRunThrowAnim(hv);
                return;
            }

            if (wasWorldPaused) return;
            float scale = Mathf.Max(0.05f, unit.TimeScale);
            rt.Elapsed += frameDt * scale;
            if (rt.Elapsed >= HeiRunThrowDuration)
                StopHeiRunThrowAnim(hv);
        }

        /// <summary>
        /// Pure upper-body procedural run-throw applied strictly above Bip01 Spine (Spine1, Head, both arms via 2-bone IK).
        /// Leaves Bip01, Pelvis, Spine, legs, and trenchcoat tails 100% driven by the walk cycle (in hei.fbx both thighs are
        /// children of Bip01 Spine, so Layer-1 mixing or twisting Spine corrupts running legs and pitches the torso into the floor).
        /// </summary>
        void ApplyHeiRunThrowPose(HeiLoadoutView hv, Entry e, Unit unit)
        {
            if (wasWorldPaused) return;
            var rt = hv?.RunThrowRig;
            if (rt == null || rt.Elapsed >= HeiRunThrowDuration) return;
            if (e?.Transform == null || e.Animation == null || !e.Animation.enabled || !e.Animation.isPlaying) return;
            if (unit == null || !unit.IsAlive || unit.IsStunned || unit.Casting != null || unit.Dash != null) return;
            if (HeiW.Of(unit) is HeiW w && (w.IsAirborne || w.TowSpinActive || w.IsGroundSpinning)) return;
            if (HeiT.Of(unit)?.Holding == true) return;

            EnsureHeiPoseBones(e, hv);
            var rig = hv.PoseRig;
            if (rig == null || rig.Spine1 == null) return;
            if (rig.CrouchSliding || rig.QPullGrabBlend > 0.005f || rig.QPullElapsed < HeiQPullDuration
                || rig.TowThrowFollowElapsed < HeiTowThrowFollowDuration)
                return;

            Vector3 rFwd = e.Transform.forward;
            rFwd.y = 0f;
            if (rFwd.sqrMagnitude < 1e-4f) rFwd = Vector3.forward;
            else rFwd.Normalize();
            Vector3 rUp = Vector3.up;
            Vector3 rRight = Vector3.Cross(rUp, rFwd).normalized;

            Vector3 aimDir = rt.AimWorldDir;
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 1e-4f) aimDir = rFwd;
            else aimDir.Normalize();
            Vector3 aimRight = Vector3.Cross(rUp, aimDir).normalized;

            float t = rt.Elapsed;
            float inW = SmoothStep01(t / 0.050f);
            float outW = 1f - SmoothStep01((t - 0.23f) / (HeiRunThrowDuration - 0.23f));
            float env = inW * outW;
            if (env <= 0.005f) return;

            float windW = SmoothStep01(t / 0.060f) * (1f - SmoothStep01((t - 0.060f) / 0.075f));
            float whipU = SmoothStep01((t - 0.050f) / 0.090f); // 0 -> 1 right across AttackPoint (0.14s) release!
            float followU = SmoothStep01((t - 0.140f) / 0.105f);

            bool sidearm = !rt.Toggle;
            float yawDeg = Vector3.SignedAngle(rFwd, aimDir, rUp);
            float baseAimYaw = Mathf.Clamp(yawDeg, -76f, 76f);
            float strokeYaw = sidearm
                ? Mathf.Lerp(-32f, 30f, whipU) + 6f * followU
                : Mathf.Lerp(30f, -22f, whipU) - 6f * followU;
            float totalSpineYaw = Mathf.Clamp(baseAimYaw + strokeYaw * 0.85f, -90f, 90f) * env;
            float liftScale = e.Clip == "walk" ? 1f : 0.25f;
            float chestLiftPitch = (-16f - 5f * windW + 6f * followU) * env * liftScale;
            float torsoRoll = (sidearm ? -8f : 8f) * (0.35f + 0.65f * whipU) * env;

            RotateBoneInWorldAxis(rig.Spine1, rRight, chestLiftPitch);
            RotateBoneInWorldAxis(rig.Spine1, rUp, totalSpineYaw);
            RotateBoneInWorldAxis(rig.Spine1, aimDir, torsoRoll);

            float headTrackYaw = Mathf.Clamp(yawDeg - totalSpineYaw, -56f, 56f) * env;
            RotateBoneInWorldAxis(rig.Head, rUp, headTrackYaw);
            RotateBoneInWorldAxis(rig.Head, rRight, -chestLiftPitch * 0.65f);

            if (rig.RUpperArm != null && rig.RForearm != null && rig.RHand != null)
            {
                Vector3 rSh = rig.RUpperArm.position;
                Vector3 rWindPos = sidearm
                    ? rSh - aimRight * 0.42f + aimDir * 0.14f - rUp * 0.08f
                    : rSh + aimRight * 0.18f - aimDir * 0.28f + rUp * 0.30f;
                Vector3 rReleasePos = rSh + aimDir * 0.72f + rUp * (sidearm ? -0.02f : 0.02f);
                Vector3 rFollowPos = sidearm
                    ? rSh + aimDir * 0.46f + aimRight * 0.34f - rUp * 0.10f
                    : rSh + aimDir * 0.50f - aimRight * 0.12f - rUp * 0.22f;

                Vector3 rTarget = whipU < 1f
                    ? Vector3.Lerp(rWindPos, rReleasePos, whipU)
                    : Vector3.Lerp(rReleasePos, rFollowPos, followU);
                Vector3 rPoleStart = sidearm
                    ? (aimRight * 0.70f - rUp * 0.55f - aimDir * 0.25f).normalized
                    : (aimRight * 0.65f + rUp * 0.50f - aimDir * 0.25f).normalized;
                Vector3 rPoleEnd = (aimRight * 0.65f - rUp * 0.65f - aimDir * 0.20f).normalized;
                Vector3 rPole = Vector3.Slerp(rPoleStart, rPoleEnd, followU).normalized;
                SolveHeiTwoBoneArmIK(rig.RUpperArm, rig.RForearm, rig.RForeTwist, rig.RHand, rTarget, rPole, env);
            }

            if (rig.LUpperArm != null && rig.LForearm != null && rig.LHand != null)
            {
                Vector3 chestFwd = Quaternion.AngleAxis(totalSpineYaw, rUp) * rFwd;
                Vector3 chestRight = Vector3.Cross(rUp, chestFwd).normalized;
                Vector3 lSh = rig.LUpperArm.position;
                Vector3 lCockPos = lSh + chestFwd * 0.34f - chestRight * 0.10f - rUp * 0.06f;
                Vector3 lWhipPos = lSh - chestFwd * 0.34f - chestRight * 0.22f - rUp * 0.08f;
                Vector3 lTarget = Vector3.Lerp(lCockPos, lWhipPos, whipU);
                Vector3 lPole = (-chestRight * 0.65f - rUp * 0.65f - chestFwd * 0.30f).normalized;
                float lWeight = env * Mathf.Lerp(0.85f, 0.40f, Mathf.Clamp01((Mathf.Abs(yawDeg) - 85f) / 60f));
                SolveHeiTwoBoneArmIK(rig.LUpperArm, rig.LForearm, rig.LForeTwist, rig.LHand, lTarget, lPole, lWeight);
            }
        }
    }
}
