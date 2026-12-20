using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly Vector3 BillyHighnoonFloorColor = new Vector3(255f, 40f, 30f);
        static readonly Vector3 BillyHighnoonWallColor = new Vector3(255f, 90f, 60f);
        static readonly Vector3 BillyHighnoonEdgeColor = new Vector3(255f, 235f, 210f);
        static readonly Vector3 BillyComboFloorColor = new Vector3(20f, 105f, 255f);
        static readonly Vector3 BillyComboWallColor = new Vector3(60f, 165f, 255f);
        static readonly Vector3 BillyComboEdgeColor = new Vector3(170f, 228f, 255f);
        static readonly Vector3 BillyFlashColor = new Vector3(255f, 255f, 255f);
        static readonly Vector3 BillySnapColor = new Vector3(190f, 235f, 255f);

        static readonly string[] BillyShotSounds =
        {
            "Billy/billy_shot_1", "Billy/billy_shot_2", "Billy/billy_shot_3", "Billy/billy_shot_4",
        };
        static readonly string[] BillyMultiSounds =
        {
            "Billy/billy_multi", "Billy/billy_multi_1", "Billy/billy_multi_2",
        };
        static readonly string[] BillySkillVo =
        {
            "Billy/s105_skill1", "Billy/s105_skill2", "Billy/s105_skill3", "Billy/s105_extraattack",
        };

        sealed class BillyHoleMarkState
        {
            public byte Holes;
            public VfxPlayer.Effect Fx;
        }

        sealed class BillyCasingState
        {
            public VfxPlayer.Effect Fx;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Yaw, Pitch, Roll;
            public float YawSpeed, PitchSpeed, RollSpeed;
            public float BaseScale;
            public float RestRemaining;
            public byte Bounces;
            public bool Resting;
            public bool Static;
        }

        readonly Dictionary<int, BillyHoleMarkState> billyHoleMarks = new Dictionary<int, BillyHoleMarkState>(4);
        readonly List<BillyCasingState> billyCasings = new List<BillyCasingState>(32);

        static void PlayBillyVoice(Entry e, string clipPath, float volumeScale = 0.85f)
        {
            if (e == null || e.VoiceAudio == null || !e.VoiceAudio.isActiveAndEnabled || string.IsNullOrEmpty(clipPath)) return;
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip != null && !PhantomSounds.ShouldSuppressRealSound()) e.VoiceAudio.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        static string RandomBillyShotSound() => BillyShotSounds[Random.Range(0, BillyShotSounds.Length)];
        static string RandomBillyMultiSound() => BillyMultiSounds[Random.Range(0, BillyMultiSounds.Length)];

        const float BillyChestHeight = 1.35f;
        const float BillyGroundImpactHeight = 0.04f;
        const float BillyBulletMinFxLife = 0.06f;
        const float BillyLiveFxDuration = 999f;

        void HandleBillyCue(BillyLoadoutView bv, Entry e, Unit unit, Ability ab, in SimEvent ev, bool own, bool hidden)
        {
            var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
            bool posVisible = ev.Position != default ? IsPointVisible(ev.Position) : !hidden;
            var facingWorld = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            if (facingWorld.sqrMagnitude < 1e-5f) facingWorld = e.Transform.forward;

            switch (ab)
            {
                case BillyD _:
                    switch (ev.SecondaryId)
                    {
                        case BillyD.CueArmedOn:
                            if (!hidden) PlaySound(e, "Billy/billy_d_on", 0.9f);
                            break;
                        case BillyD.CueArmedOff:
                            if (!hidden) PlaySound(e, "Billy/billy_d_off", 0.9f);
                            break;
                        case BillyD.CueAttackFire:
                            if (!hidden)
                            {
                                var dir = worldPos - e.Transform.position;
                                dir.y = 0f;
                                SpawnBillyMuzzle(bv, e, unit, dir.sqrMagnitude > 1e-4f ? dir.normalized : facingWorld,
                                    1, AbilityVisual.BillyGunflashFx);
                                PlaySound(e, RandomBillyShotSound(), 0.75f);
                            }
                            break;
                        case BillyD.CueAttackHit:
                            if (posVisible)
                                SpawnBillyImpact(unit, worldPos + Vector3.up * BillyChestHeight, e.Transform.position,
                                    bloodPath: null, empowered: false);
                            break;
                        case BillyD.CueWantedPicked:
                        {
                            bool lenLocal = !own && boundClient?.World is Simulation bw
                                && bw.GetUnit(boundClient.OwnUnitId) is Unit vu && vu.Team != unit.Team && bw.HasLenStealth(unit);
                            if (!lenLocal)
                                GameAudioManager.PlayGlobalSfx(LoadClip("Billy/billy_d_on", defaultIkkiFolder: false), 0.95f);
                            else if (!hidden)
                                PlaySound(e, "Billy/billy_d_on", 0.95f);
                            break;
                        }
                        case BillyD.CueWantedClaimed:
                        {
                            bool lenLocal = !own && boundClient?.World is Simulation bw
                                && bw.GetUnit(boundClient.OwnUnitId) is Unit vu && vu.Team != unit.Team && bw.HasLenStealth(unit);
                            if (!lenLocal)
                                GameAudioManager.PlayGlobalSfx(LoadClip("Billy/billy_highnoon_fire", defaultIkkiFolder: false), 1.0f);
                            else if (!hidden)
                                PlaySound(e, "Billy/billy_highnoon_fire", 1.0f);
                            break;
                        }
                        case BillyD.CueWantedPing:
                            if (own) bv.WantedPingRestartPending = true;
                            break;
                        case BillyD.CueJump:
                            if (GameSettings.Current.FirstPersonJumpSound && (!hidden || own))
                                PlaySound(e, "Billy/billy_jump", own ? 0.85f : 0.78f);
                            break;
                        case BillyD.CueKnifeSwitch:
                            if (!own && !hidden) PlaySound(e, "Billy/Knives/karambit_draw", 0.55f);
                            break;
                        case BillyD.CueKnifeHolster:
                            if (!own && !hidden) PlaySound(e, "Billy/billy_d_off", 0.45f);
                            break;
                        case BillyD.CueKnifeLightSwing:
                        {
                            string sfx = Random.value < 0.5f ? "Billy/Knives/knife_slash1" : "Billy/Knives/knife_slash2";
                            if (own)
                            {
                                PlayFirstPersonKnifeCombatSwing(unit, heavy: false);
                                PlayBillyKnifeSfx(unit, sfx, 0.72f);
                            }
                            else if (!hidden)
                            {
                                PlaySound(e, sfx, 0.70f);
                            }
                            if (!hidden && (!own || !IsOwnBillyPermanentFirstPerson(unit)))
                            {
                                bool alt = bv.TriggerThirdPersonKnifeSwing(heavy: false);
                                SpawnBillyThirdPersonKnifeSlashFx(e, unit, facingWorld, heavy: false, alt: alt);
                            }
                            break;
                        }
                        case BillyD.CueKnifeHeavySwing:
                            if (own)
                            {
                                PlayFirstPersonKnifeCombatSwing(unit, heavy: true);
                                PlayBillyKnifeSfx(unit, "Billy/Knives/knife_heavy_swing", 0.80f);
                            }
                            else if (!hidden)
                            {
                                PlaySound(e, "Billy/Knives/knife_heavy_swing", 0.78f);
                            }
                            if (!hidden && (!own || !IsOwnBillyPermanentFirstPerson(unit)))
                            {
                                bv.TriggerThirdPersonKnifeSwing(heavy: true);
                                SpawnBillyThirdPersonKnifeSlashFx(e, unit, facingWorld, heavy: true, alt: false);
                            }
                            break;
                        case BillyD.CueKnifeHit:
                        {
                            var hitPos = worldPos + Vector3.up * BillyChestHeight;
                            if (posVisible || own)
                                SpawnBillyKnifeImpact(unit, hitPos, e.Transform.position, heavy: false, backstab: false);
                            string hitSfx = Random.value < 0.5f ? "Billy/Knives/knife_hit_light1" : "Billy/Knives/knife_hit_light2";
                            if (own)
                            {
                                PlayBillyKnifeSfx(unit, hitSfx, 0.85f);
                                TriggerBillyFpHitmarker(unit);
                                FollowCamera.Shake(2.2f, 0.08f);
                            }
                            else if (posVisible)
                                PlayPositionalSound(hitSfx, hitPos, unit.TimeScale, unit.Id, 0.78f);
                            break;
                        }
                        case BillyD.CueKnifeHitHeavy:
                        {
                            var hitPos = worldPos + Vector3.up * BillyChestHeight;
                            if (posVisible || own)
                                SpawnBillyKnifeImpact(unit, hitPos, e.Transform.position, heavy: true, backstab: false);
                            if (own)
                            {
                                PlayBillyKnifeSfx(unit, "Billy/Knives/knife_hit_heavy", 0.92f);
                                TriggerBillyFpHitmarker(unit);
                                FollowCamera.Shake(4.2f, 0.12f);
                            }
                            else if (posVisible)
                                PlayPositionalSound("Billy/Knives/knife_hit_heavy", hitPos, unit.TimeScale, unit.Id, 0.85f);
                            break;
                        }
                        case BillyD.CueKnifeBackstab:
                        {
                            var hitPos = worldPos + Vector3.up * BillyChestHeight;
                            if (posVisible || own)
                                SpawnBillyKnifeImpact(unit, hitPos, e.Transform.position, heavy: true, backstab: true);
                            if (own)
                            {
                                PlayFirstPersonKnifeCombatSwing(unit, heavy: true, backstab: true);
                                PlayBillyKnifeSfx(unit, "Billy/Knives/knife_backstab_flesh", 0.96f);
                                PlayBillyKnifeSfx(unit, "Billy/Knives/knife_backstab_metal", 0.86f);
                                if (GameSettings.Current.FirstPersonKnife == FirstPersonKnifeStyle.Butterfly)
                                    PlayBillyKnifeSfx(unit, "Billy/Knives/bknife_backstab", 0.72f);
                                TriggerBillyFpHitmarker(unit, headshot: true, showHeadshotBanner: false);
                                FollowCamera.Shake(6.5f, 0.16f);
                            }
                            else if (posVisible)
                            {
                                PlayPositionalSound("Billy/Knives/knife_backstab_flesh", hitPos, unit.TimeScale, unit.Id, 0.90f);
                                PlayPositionalSound("Billy/Knives/knife_backstab_metal", hitPos, unit.TimeScale, unit.Id, 0.80f);
                            }
                            break;
                        }
                    }
                    break;

                case BillyF _:
                    if (!hidden) PlaySound(e, "Billy/billy_reload", 0.95f);
                    if (own) TriggerBillyFpReload(unit);
                    break;

                case BillyQ _:
                    switch (ev.SecondaryId)
                    {
                        case BillyQ.CueShoot:
                        case BillyQ.CueShootD:
                        case BillyQ.CueShootStance:
                            if (!hidden)
                            {
                                bool d = ev.SecondaryId == BillyQ.CueShootD;
                                bool stanceShot = ev.SecondaryId == BillyQ.CueShootStance;
                                if (!own || unit.Id != FirstPersonHiddenUnitId)
                                    SpawnBillyMuzzle(bv, e, unit, facingWorld, 1,
                                        d ? AbilityVisual.BillyGunflashDFx : AbilityVisual.BillyGunflashFx);
                                if (BillyTalents.HasQuickdraw(unit) && e.Animation != null)
                                {
                                    if (stanceShot && e.Animation["attack"] != null)
                                    {
                                        PlayFromStart(e, "attack", 1.65f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.03f);
                                        e.ActionBaseRate = 1.65f;
                                        e.ActionRemaining = 0.20f;
                                        e.PlayOutRate = 1.25f;
                                    }
                                    else if (e.Clip == "trickshot" && e.Animation["trickshot"] is AnimationState ts && ts.time < 0.24f)
                                    {
                                        ts.time = 0.24f;
                                        e.ActionBaseRate = 1.35f;
                                        ts.speed = 1.35f * unit.TimeScale;
                                    }
                                }
                                PlaySound(e, RandomBillyShotSound(), 0.9f);
                                if (Random.value < 0.4f) PlayBillyVoice(e, BillySkillVo[Random.Range(0, BillySkillVo.Length)], 0.7f);
                            }
                            if (own) TriggerBillyFpRecoil(unit, 0.78f, spinCylinder: true);
                            break;
                        case BillyQ.CueGroundRicochet:
                        case BillyQ.CueGroundRicochetD:
                            if (posVisible)
                            {
                                if (ev.SecondaryId == BillyQ.CueGroundRicochetD)
                                    SpawnBillyBurstD(unit, worldPos + Vector3.up * 0.18f, e.Transform.position - worldPos);
                                else
                                    SpawnBillyDust(unit, worldPos);
                                PlayPositionalSound("Billy/billy_ricochet", worldPos, unit.TimeScale, unit.Id, 0.85f);
                            }
                            break;
                        case BillyQ.CueUnitRicochet:
                            if (posVisible)
                                PlayPositionalSound("Billy/billy_ricochet", worldPos, unit.TimeScale, unit.Id, 0.9f);
                            break;
                        case BillyQ.CueHit:
                        case BillyQ.CueHitD:
                            if (posVisible)
                                SpawnBillyImpact(unit, worldPos + Vector3.up * BillyChestHeight, e.Transform.position,
                                    AbilityVisual.BillyBloodSFx, ev.SecondaryId == BillyQ.CueHitD);
                            if (own) TriggerBillyFpHitmarker(unit);
                            break;
                        default:
                            if (BillyQ.TryDecodeHeadshotCue(ev.SecondaryId, out int hsTargetId))
                            {
                                var headHitPos = ResolveTargetHeadWorld(hsTargetId, worldPos + Vector3.up * 1.75f);
                                if (posVisible || own)
                                {
                                    SpawnBillyImpact(unit, headHitPos, e.Transform.position, AbilityVisual.BillyBloodLFx, empowered: true);
                                    SpawnTimed(AbilityVisual.BillyHitsparksFx, unit, -1, null, 0.7f, headHitPos, Quaternion.identity);
                                    AddCallout(hsTargetId, headHitPos + Vector3.up * 0.35f, CombatCalloutKind.Headshot);
                                }
                                if (own)
                                {
                                    PlaySound(e, "Billy/billy_impact", 0.95f);
                                    PlaySound(e, "Billy/billy_ricochet", 0.90f);
                                    TriggerBillyFpHitmarker(unit, headshot: true);
                                }
                            }
                            break;
                    }
                    break;

                case BillyW _:
                    switch (ev.SecondaryId)
                    {
                        case BillyW.CueShoot:
                        case BillyW.CueShootD:
                            if (!hidden)
                            {
                                bool d = ev.SecondaryId == BillyW.CueShootD;
                                if (!own || unit.Id != FirstPersonHiddenUnitId)
                                    SpawnBillyMuzzle(bv, e, unit, facingWorld, 1,
                                        d ? AbilityVisual.BillyGunflashDFx : AbilityVisual.BillyGunflashFx);
                                if (BillyTalents.HasQuickdraw(unit) && e.Animation != null
                                    && e.Clip == "triple_shot" && e.Animation["triple_shot"] is AnimationState ws && ws.time < 0.28f)
                                {
                                    ws.time = 0.28f;
                                    e.ActionBaseRate = 1.35f;
                                    ws.speed = 1.35f * unit.TimeScale;
                                }
                                PlaySound(e, RandomBillyMultiSound(), 0.9f);
                                if (Random.value < 0.45f) PlayBillyVoice(e, BillySkillVo[Random.Range(0, BillySkillVo.Length)], 0.7f);
                            }
                            if (own) TriggerBillyFpRecoil(unit, 1.15f, spinCylinder: false);
                            break;
                        case BillyW.CueShatter:
                        case BillyW.CueShatterD:
                            if (posVisible)
                            {
                                var shPos = worldPos + Vector3.up * BillyChestHeight;
                                var back = e.Transform.position - worldPos;
                                back.y = 0f;
                                var backRot = back.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(back.normalized) : Quaternion.identity;
                                if (ev.SecondaryId == BillyW.CueShatterD)
                                    SpawnBillyBurstD(unit, shPos, back);
                                else
                                    SpawnBillyDust(unit, shPos);
                                var shSp = SpawnTimed(AbilityVisual.BillyHitsparksFx, unit, -1, null, 1.0f, shPos, backRot);
                                if (shSp != null)
                                {
                                    shSp.SetControlPoint(0, shPos, backRot);
                                    shSp.SetControlPoint(3, shPos, backRot);
                                }
                                PlayPositionalSound("Billy/billy_ricochet", worldPos, unit.TimeScale, unit.Id, 0.95f);
                            }
                            break;
                        case BillyW.CuePrimaryHit:
                        case BillyW.CuePelletHit:
                        case BillyW.CuePelletHitD:
                            if (posVisible)
                                SpawnBillyImpact(unit, worldPos + Vector3.up * BillyChestHeight, e.Transform.position,
                                    AbilityVisual.BillyBloodSFx, ev.SecondaryId == BillyW.CuePelletHitD);
                            if (own) TriggerBillyFpHitmarker(unit);
                            break;
                    }
                    break;

                case BillyE _:
                    switch (ev.SecondaryId)
                    {
                        case BillyE.CueDashShoot:
                        {
                            Vector3 shootWorld = facingWorld;
                            bool fpForwardFlash = true;
                            if (BillyTalents.HasFirstPerson(unit) && unit.Dash != null)
                            {
                                var dd = unit.Dash.Destination - unit.Position;
                                if (dd.LengthSquared() > 1e-4f)
                                {
                                    var sd = -System.Numerics.Vector2.Normalize(dd);
                                    shootWorld = new Vector3(sd.X, 0f, sd.Y);
                                    fpForwardFlash = System.Numerics.Vector2.Dot(sd, unit.Facing) > 0.35f;
                                }
                            }
                            if (!hidden)
                            {
                                if (!own || unit.Id != FirstPersonHiddenUnitId)
                                    SpawnBillyMuzzle(bv, e, unit, shootWorld, casingCount: 3, flashPath: AbilityVisual.BillyGunflashDFx);
                                PlaySound(e, RandomBillyMultiSound(), 0.9f);
                            }
                            if (own) TriggerBillyFpRecoil(unit, 0.95f, spinCylinder: true, spawnMuzzleFlash: fpForwardFlash);
                            break;
                        }
                        case BillyE.CueBulletHit:
                            if (posVisible)
                                SpawnBillyImpact(unit, worldPos + Vector3.up * BillyChestHeight, e.Transform.position,
                                    AbilityVisual.BillyBloodSFx, empowered: true);
                            if (own) TriggerBillyFpHitmarker(unit);
                            break;
                        case BillyE.CueStanceEnter:
                            if (!hidden)
                            {
                                PlaySound(e, "Billy/billy_d_on", 0.85f);
                                SpawnBillyDust(unit, e.Transform.position);
                            }
                            break;
                    }
                    break;

                case BillyR _:
                {
                    BillyR.DecodeCue(ev.SecondaryId, out int kind, out int targetId);
                    if (kind == BillyR.CueFireStart && !hidden)
                    {
                        PlaySound(e, "Billy/billy_highnoon_fire", 1f);
                        PlayBillyVoice(e, "Billy/billy_np_fire", 0.95f);
                    }
                    else if (kind == BillyR.CueShot || kind == BillyR.CueShotD)
                    {
                        bool d = kind == BillyR.CueShotD;
                        var hitPos = ResolveTargetHitWorld(targetId, worldPos + Vector3.up * 0.95f);
                        var gunPos = bv.GunWorldPos(e);
                        var dir = hitPos - gunPos;
                        if (!hidden && (!own || unit.Id != FirstPersonHiddenUnitId)) SpawnBillyMuzzle(bv, e, unit, dir, 1,
                            d ? AbilityVisual.BillyGunflashDFx : AbilityVisual.BillyGunflashFx);
                        if (!hidden || posVisible)
                        {
                            SpawnBillyTracer(unit, gunPos, hitPos, d);
                            SpawnBillyImpact(unit, hitPos, e.Transform.position, AbilityVisual.BillyBloodMFx, d);
                        }
                        if (own)
                        {
                            FollowCamera.Shake(4.0f, 0.14f);
                            TriggerBillyFpRecoil(unit, 0.65f, spinCylinder: true);
                            TriggerBillyFpHitmarker(unit);
                        }
                    }
                    break;
                }

                case BillyT _:
                {
                    BillyT.DecodeCue(ev.SecondaryId, out int kind, out int targetId);
                    if (kind == BillyT.CueTrigger)
                    {
                        var targetGround = ResolveTargetGroundWorld(targetId, worldPos);
                        if (!hidden)
                            SpawnBillySnapLine(unit, e.Transform.position, targetGround, targetId);
                        else if (posVisible)
                            SpawnBillyTriggerCrosshair(unit, targetId);
                        if (own) FollowCamera.Shake(5.5f, 0.18f);
                    }
                    else if (kind == BillyT.CueShot)
                    {
                        var targetPos = ResolveTargetHitWorld(targetId, worldPos + Vector3.up * 0.95f);
                        var gunPos = bv.GunWorldPos(e);
                        var dir = targetPos - gunPos;
                        if (!hidden)
                        {
                            SpawnBillyMuzzle(bv, e, unit, dir, 1, AbilityVisual.BillyGunflashTFx);
                            SpawnBillyShotRing(e, unit, dir);
                            if (BillyT.Of(unit)?.ShotsFired <= 1)
                            {
                                PlaySound(e, "Billy/billy_combo_fire", 1f);
                                PlayBillyVoice(e, "Billy/billy_np_fire", 1f);
                            }
                        }
                    }
                    else if (kind == BillyT.CueHit)
                    {
                        if (posVisible)
                        {
                            var hitPos = ResolveTargetHitWorld(targetId, worldPos + Vector3.up * 0.95f);
                            SpawnBillyImpact(unit, hitPos, e.Transform.position, AbilityVisual.BillyBloodLFx, empowered: false);
                            SpawnTimed(AbilityVisual.BillyComboBlastFx, unit, -1, null, 1.8f, hitPos, Quaternion.identity);
                        }
                        if (own)
                        {
                            FollowCamera.Shake(5.0f, 0.15f);
                            TriggerBillyFpHitmarker(unit);
                        }
                    }
                    break;
                }

                case BillyCombo gc:
                    HandleBillyComboCue(bv, e, unit, gc, in ev, own, hidden);
                    break;
            }
        }

        Vector3 ResolveTargetHitWorld(int targetId, Vector3 fallback)
        {
            var te = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            return te != null && te.Transform != null ? HitPos(te, BillyChestHeight) : fallback;
        }

        Vector3 ResolveTargetGroundWorld(int targetId, Vector3 fallback)
        {
            var te = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            return te != null && te.Transform != null ? te.Transform.position : fallback;
        }

        // Geometric center & baked principal axis of azusa_bullet.mdx at seq[1] frame 0 (KGRT = identity) in Unity meters at scale 1.
        static readonly Vector3 BillyCasingLocalCenter = new Vector3(0.0627f, 0.9157f, 0.3169f);
        static readonly Quaternion BillyCasingAlignRot =
            Quaternion.FromToRotation(new Vector3(-0.4593f, 0.7899f, 0.4063f), Vector3.forward);
        const float BillyCasingRadius = 0.024f;
        const float BillyCasingGravity = 13.5f;
        const float BillyCasingMinRestSeconds = 15f;
        const float BillyCasingMaxRestSeconds = 18f;
        const float BillyCasingFadeSeconds = 0.7f;
        const int MaxBillyCasings = 160;

        void SpawnBillyMuzzle(BillyLoadoutView bv, Entry e, Unit unit, Vector3 dirWorld, int casingCount = 1, string flashPath = null)
        {
            var gunPos = bv.GunWorldPos(e);
            dirWorld.y = 0f;
            var rot = dirWorld.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(dirWorld.normalized) : e.Transform.rotation;
            var fx = SpawnTimed(flashPath ?? AbilityVisual.BillyGunflashFx, unit, -1, null, 0.85f, gunPos, rot);
            if (fx != null)
            {
                fx.SetControlPoint(0, gunPos, rot);
                fx.SetControlPoint(3, gunPos, rot);
            }
            SpawnBillyCasings(gunPos, rot, casingCount);
        }

        void SpawnBillyCasings(Vector3 gunPos, Quaternion aimRot, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (billyCasings.Count >= MaxBillyCasings)
                {
                    billyCasings[0].Fx?.Destroy();
                    billyCasings.RemoveAt(0);
                }

                var fx = VfxPlayer.Play(AbilityVisual.BillyCasingFx, gunPos, Quaternion.identity);
                if (fx == null) continue;

                float scale = Random.Range(0.95f, 1.15f);
                fx.SetSequence(1);
                fx.TimeScale = 0f;
                fx.Scale = scale;

                float fanYaw = count > 1 ? (i - (count - 1) * 0.5f) * 24f : 0f;
                var ejectRot = aimRot * Quaternion.Euler(0f, fanYaw + Random.Range(-22f, 22f), 0f);
                var right = ejectRot * Vector3.right;
                var back = ejectRot * Vector3.back;

                var c = new BillyCasingState
                {
                    Fx = fx,
                    Pos = gunPos,
                    Vel = right * Random.Range(1.7f, 2.9f)
                        + back * Random.Range(-0.35f, 0.65f)
                        + Vector3.up * Random.Range(2.5f, 3.7f),
                    Yaw = aimRot.eulerAngles.y + Random.Range(-40f, 40f),
                    Pitch = Random.Range(-45f, 45f),
                    Roll = Random.Range(0f, 360f),
                    YawSpeed = Random.Range(-280f, 280f),
                    PitchSpeed = Random.Range(540f, 920f) * (Random.value < 0.5f ? 1f : -1f),
                    RollSpeed = Random.Range(-420f, 420f),
                    BaseScale = scale,
                };
                ApplyBillyCasingTransform(c);
                billyCasings.Add(c);
            }
        }

        static void ApplyBillyCasingTransform(BillyCasingState c, float sinkMeters = 0f)
        {
            var desiredRot = Quaternion.Euler(c.Pitch, c.Yaw, c.Roll);
            var worldRot = desiredRot * BillyCasingAlignRot;
            float s = c.Fx.Scale;
            var center = sinkMeters > 0f ? new Vector3(c.Pos.x, c.Pos.y - sinkMeters, c.Pos.z) : c.Pos;
            c.Fx.SetControlPoint(0, center - worldRot * (BillyCasingLocalCenter * s), worldRot);
        }

        void StepBillyWorldFx(bool worldPaused)
        {
            StepBilly3pSlashFx(worldPaused);
            if (worldPaused || billyCasings.Count == 0) return;
            float dt = Mathf.Min(frameDt, 0.05f) * Mathf.Max(0f, ViewClock.GlobalTimeScale);
            if (dt <= 0f) return;

            for (int i = billyCasings.Count - 1; i >= 0; i--)
            {
                var c = billyCasings[i];
                if (c.Fx == null || !c.Fx.IsAlive)
                {
                    billyCasings.RemoveAt(i);
                    continue;
                }

                if (!c.Resting)
                {
                    c.Vel.y -= BillyCasingGravity * dt;
                    c.Pos += c.Vel * dt;
                    c.Yaw += c.YawSpeed * dt;
                    c.Pitch += c.PitchSpeed * dt;
                    c.Roll += c.RollSpeed * dt;

                    float floorY = WorldScale.GroundY(c.Pos.x, c.Pos.z) + BillyCasingRadius * c.BaseScale;
                    if (c.Pos.y <= floorY)
                    {
                        c.Pos.y = floorY;
                        if (c.Bounces < 2 && -c.Vel.y > 0.75f)
                        {
                            c.Bounces++;
                            c.Vel.y = -c.Vel.y * (c.Bounces == 1 ? 0.38f : 0.26f);
                            c.Vel.x *= 0.62f;
                            c.Vel.z *= 0.62f;
                            if (c.Bounces == 1)
                            {
                                c.Vel.x += Random.Range(-0.35f, 0.35f);
                                c.Vel.z += Random.Range(-0.35f, 0.35f);
                            }
                            c.PitchSpeed *= 0.55f;
                            c.YawSpeed = Random.Range(-180f, 180f);
                            c.RollSpeed *= 0.60f;
                        }
                        else
                        {
                            c.Resting = true;
                            c.Vel.y = 0f;
                            c.Vel.x *= 0.45f;
                            c.Vel.z *= 0.45f;
                            c.RestRemaining = Random.Range(BillyCasingMinRestSeconds, BillyCasingMaxRestSeconds);
                            float p = Mathf.DeltaAngle(0f, c.Pitch);
                            if (p > 90f) { p -= 180f; c.Yaw += 180f; }
                            else if (p < -90f) { p += 180f; c.Yaw += 180f; }
                            c.Pitch = p;
                        }
                    }
                    ApplyBillyCasingTransform(c);
                    continue;
                }

                c.RestRemaining -= dt;
                if (c.RestRemaining <= 0f)
                {
                    c.Fx.Destroy();
                    billyCasings.RemoveAt(i);
                    continue;
                }

                if (!c.Static)
                {
                    float drag = Mathf.Exp(-11f * dt);
                    c.Pos.x += c.Vel.x * dt;
                    c.Pos.z += c.Vel.z * dt;
                    c.Pos.y = WorldScale.GroundY(c.Pos.x, c.Pos.z) + BillyCasingRadius * c.BaseScale;
                    c.Vel.x *= drag;
                    c.Vel.z *= drag;
                    c.Pitch *= Mathf.Exp(-18f * dt);
                    float horizSq = c.Vel.x * c.Vel.x + c.Vel.z * c.Vel.z;
                    c.Roll += Mathf.Sqrt(horizSq) * 520f * dt;
                    if (Mathf.Abs(c.Pitch) < 0.5f && horizSq < 0.0004f)
                    {
                        c.Pitch = 0f;
                        c.Vel = Vector3.zero;
                        c.Static = true;
                    }
                    ApplyBillyCasingTransform(c);
                }
                else if (c.RestRemaining < BillyCasingFadeSeconds)
                {
                    float t = Mathf.Clamp01(c.RestRemaining / BillyCasingFadeSeconds);
                    c.Fx.Scale = c.BaseScale * (t * t);
                    ApplyBillyCasingTransform(c, sinkMeters: (1f - t) * 0.02f);
                }
            }
        }

        void SpawnBillyBurstD(Unit owner, Vector3 pos, Vector3 backWorld)
        {
            backWorld.y = 0f;
            var rot = backWorld.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(backWorld.normalized) : Quaternion.identity;
            var fx = SpawnTimed(AbilityVisual.BillyBurstDFx, owner, -1, null, 0.8f, pos, rot);
            if (fx != null)
            {
                fx.SetControlPoint(0, pos, rot);
                fx.SetControlPoint(3, pos, rot);
            }
        }

        void SpawnBillyDust(Unit owner, Vector3 groundPos)
        {
            var fx = SpawnTimed(AbilityVisual.BillyRicochetDustFx, owner, -1, null, 1.2f, groundPos, Quaternion.identity);
            fx?.SetControlPoint(0, groundPos, Quaternion.identity);
        }

        void SpawnBillyImpact(Unit owner, Vector3 hitPos, Vector3 shooterWorld, string bloodPath, bool empowered)
        {
            var back = shooterWorld - hitPos;
            back.y = 0f;
            var backRot = back.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(back.normalized) : Quaternion.identity;
            var spark = SpawnTimed(AbilityVisual.BillyHitsparksFx, owner, -1, null, 1.0f, hitPos, backRot);
            if (spark != null)
            {
                spark.SetControlPoint(0, hitPos, backRot);
                spark.SetControlPoint(3, hitPos, backRot);
            }
            PlayPositionalSound("Billy/billy_impact", hitPos, owner?.TimeScale ?? 1f, owner?.Id ?? -1, 0.7f);

            if (empowered) SpawnBillyBurstD(owner, hitPos, back);
            if (string.IsNullOrEmpty(bloodPath)) return;

            if (!empowered) SpawnBillyDust(owner, hitPos);
            var blood = SpawnTimed(bloodPath, owner, -1, null, 1.6f, hitPos, backRot);
            if (blood != null)
            {
                blood.SetControlPoint(0, hitPos, Quaternion.identity);
                blood.SetControlPoint(1, hitPos, backRot);
            }
        }

        void SpawnBillyKnifeImpact(Unit owner, Vector3 hitPos, Vector3 attackerWorld, bool heavy, bool backstab)
        {
            var back = attackerWorld - hitPos;
            back.y = 0f;
            var backRot = back.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(back.normalized) : Quaternion.identity;
            string slashPath = backstab ? AbilityVisual.BillyKnifeBackstabFx : AbilityVisual.BillyKnifeHitFx;
            var slash = SpawnTimed(slashPath, owner, -1, null, backstab ? 0.55f : (heavy ? 0.45f : 0.40f), hitPos, backRot);
            if (slash != null)
            {
                slash.SetControlPoint(0, hitPos, backRot);
                slash.SetControlPoint(3, hitPos, backRot);
            }
            string bloodPath = backstab ? AbilityVisual.BillyBloodLFx
                : (heavy ? AbilityVisual.BillyBloodMFx : AbilityVisual.BillyBloodSFx);
            var blood = SpawnTimed(bloodPath, owner, -1, null, backstab ? 1.8f : 1.3f, hitPos, backRot);
            if (blood != null)
            {
                blood.SetControlPoint(0, hitPos, Quaternion.identity);
                blood.SetControlPoint(1, hitPos, backRot);
            }
        }

        void SpawnBillyTracer(Unit owner, Vector3 gunPos, Vector3 hitPos, bool empowered, bool showBulletModel = true)
        {
            var srcFrom = VfxPlayer.ToSource(gunPos);
            var srcTo = VfxPlayer.ToSource(hitPos);
            var delta = srcTo - srcFrom;
            float dist = delta.Length();
            if (dist <= 1f) return;
            const float tracerSpeed = 9000f;
            float life = Mathf.Max(0.08f, dist / tracerSpeed);
            var vel = new Vector3(delta.X / life, delta.Y / life, delta.Z / life);
            var rot = Quaternion.LookRotation((hitPos - gunPos).normalized);

            string bPath = empowered ? AbilityVisual.BillyBulletDFx : AbilityVisual.BillyBulletLinearFx;
            SpawnBillyTracerSingle(bPath, owner, gunPos, rot, vel, life, life + 0.15f);
            SpawnBillyTracerTrail(owner?.Id ?? -1, gunPos, hitPos, empowered, showBulletModel);
        }

        void SpawnBillyTracerSingle(string path, Unit owner, Vector3 start, Quaternion rot, Vector3 velSource, float life, float cleanupSec)
        {
            var fx = SpawnTimed(path, owner, -1, null, cleanupSec, start, rot);
            if (fx == null) return;
            fx.SetControlPoint(0, start, rot);
            fx.SetControlPoint(3, start, rot);
            VfxPlayer.SetControlPointValue(fx, 1, velSource);
            VfxPlayer.SetControlPointValue(fx, 5, new Vector3(life, 0f, 0f));
        }

        void SpawnBillyShotRing(Entry e, Unit owner, Vector3 dirWorld)
        {
            dirWorld.y = 0f;
            var rot = dirWorld.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(dirWorld.normalized) : e.Transform.rotation;
            var origin = e.Transform.position;
            var fx = SpawnTimed(AbilityVisual.BillyComboRingBurstFx, owner, -1, null, 1.1f, origin, rot);
            if (fx != null)
            {
                fx.SetControlPoint(0, origin, rot);
                fx.SetControlPoint(1, origin, rot);
            }
        }

        void SpawnBillySnapLine(Unit owner, Vector3 originWorld, Vector3 targetWorld, int targetId)
        {
            var line = SpawnTimed(AbilityVisual.BillyHighnoonConeFx, owner, -1, null, 0.35f, originWorld, Quaternion.identity);
            if (line != null)
            {
                line.SetControlPoint(0, originWorld, Quaternion.identity);
                line.SetControlPoint(1, originWorld, Quaternion.identity);
                line.SetControlPoint(2, targetWorld, Quaternion.identity);
                VfxPlayer.SetControlPointValue(line, 3, new Vector3(14f, 14f, 0f));
                VfxPlayer.SetControlPointValue(line, 4, BillySnapColor);
                VfxPlayer.SetControlPointValue(line, 6, new Vector3(1f, 0f, 0f));
            }
            SpawnBillyTriggerCrosshair(owner, targetId);
        }

        void SpawnBillyTriggerCrosshair(Unit owner, int targetId)
        {
            var te = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            if (te != null && te.Transform != null && !te.HiddenByFog)
            {
                var head = te.Transform.position + Vector3.up * (te.HeadHeight + 0.35f);
                SpawnTimed(AbilityVisual.BillyCrosshairFx, owner, targetId, null, 0.85f, head, Quaternion.identity);
            }
        }

        static void UpdateBillyStandoffCone(
            ref VfxPlayer.Effect floor, ref VfxPlayer.Effect wallL, ref VfxPlayer.Effect wallR, ref VfxPlayer.Effect tip,
            int clockUnitId, Vector3 originWorld, System.Numerics.Vector2 aimDir, float lengthSim, float fullAngleDeg,
            string wallPath, Vector3 floorCol, Vector3 wallCol, Vector3 edgeCol, bool hidden)
        {
            var dir = aimDir.LengthSquared() > 1e-6f
                ? System.Numerics.Vector2.Normalize(aimDir)
                : System.Numerics.Vector2.UnitX;
            float halfRad = Mathf.Clamp(fullAngleDeg, 2f, 170f) * 0.5f * Mathf.Deg2Rad;
            float cosHalf = Mathf.Max(0.05f, Mathf.Cos(halfRad));
            float halfWidthSim = lengthSim * Mathf.Tan(halfRad);
            float edgeLenSim = lengthSim / cosHalf;

            var originSim = WorldScale.ToSim(originWorld);
            var tipCenterWorld = WorldScale.ToWorld(originSim + dir * lengthSim);

            float sinH = Mathf.Sin(halfRad);
            var dirL = new System.Numerics.Vector2(dir.X * cosHalf - dir.Y * sinH, dir.X * sinH + dir.Y * cosHalf);
            var dirR = new System.Numerics.Vector2(dir.X * cosHalf + dir.Y * sinH, -dir.X * sinH + dir.Y * cosHalf);
            var cornerL = WorldScale.ToWorld(originSim + dirL * edgeLenSim);
            var cornerR = WorldScale.ToWorld(originSim + dirR * edgeLenSim);

            if (floor == null || !floor.IsAlive)
            {
                floor = VfxPlayer.Play(AbilityVisual.BillyStandoffFloorFx, originWorld, Quaternion.identity);
                floor?.BindClock(clockUnitId);
                if (floor != null)
                {
                    VfxPlayer.SetControlPointValue(floor, 4, floorCol);
                    VfxPlayer.SetControlPointValue(floor, 6, new Vector3(1f, 0f, 0f));
                }
            }
            if (wallL == null || !wallL.IsAlive)
            {
                wallL = VfxPlayer.Play(wallPath, originWorld, Quaternion.identity);
                wallL?.BindClock(clockUnitId);
                if (wallL != null)
                {
                    VfxPlayer.SetControlPointValue(wallL, 4, wallCol);
                    VfxPlayer.SetControlPointValue(wallL, 5, edgeCol);
                }
            }
            if (wallR == null || !wallR.IsAlive)
            {
                wallR = VfxPlayer.Play(wallPath, originWorld, Quaternion.identity);
                wallR?.BindClock(clockUnitId);
                if (wallR != null)
                {
                    VfxPlayer.SetControlPointValue(wallR, 4, wallCol);
                    VfxPlayer.SetControlPointValue(wallR, 5, edgeCol);
                }
            }
            if (tip == null || !tip.IsAlive)
            {
                tip = VfxPlayer.Play(AbilityVisual.BillyStandoffEdgeFx, cornerL, Quaternion.identity);
                tip?.BindClock(clockUnitId);
                if (tip != null)
                    VfxPlayer.SetControlPointValue(tip, 5, edgeCol);
            }

            if (floor != null && floor.IsAlive)
            {
                floor.Hidden = hidden;
                floor.SetControlPoint(0, originWorld, Quaternion.identity);
                floor.SetControlPoint(1, originWorld, Quaternion.identity);
                floor.SetControlPoint(2, tipCenterWorld, Quaternion.identity);
                VfxPlayer.SetControlPointValue(floor, 3, new Vector3(halfWidthSim, 0f, 0f));
            }
            if (wallL != null && wallL.IsAlive)
            {
                wallL.Hidden = hidden;
                wallL.SetControlPoint(0, originWorld, Quaternion.identity);
                wallL.SetControlPoint(1, originWorld, Quaternion.identity);
                wallL.SetControlPoint(2, cornerL, Quaternion.identity);
                VfxPlayer.SetControlPointValue(wallL, 7, new Vector3(-dirL.Y, dirL.X, 0f));
            }
            if (wallR != null && wallR.IsAlive)
            {
                wallR.Hidden = hidden;
                wallR.SetControlPoint(0, originWorld, Quaternion.identity);
                wallR.SetControlPoint(1, originWorld, Quaternion.identity);
                wallR.SetControlPoint(2, cornerR, Quaternion.identity);
                VfxPlayer.SetControlPointValue(wallR, 7, new Vector3(-dirR.Y, dirR.X, 0f));
            }
            if (tip != null && tip.IsAlive)
            {
                tip.Hidden = hidden;
                tip.SetControlPoint(0, cornerL, Quaternion.identity);
                tip.SetControlPoint(1, cornerL, Quaternion.identity);
                tip.SetControlPoint(2, cornerR, Quaternion.identity);
            }
        }

        static void SetBillyConeColors(VfxPlayer.Effect floor, VfxPlayer.Effect wallL, VfxPlayer.Effect wallR,
            VfxPlayer.Effect tip, Vector3 floorCol, Vector3 wallCol, Vector3 edgeCol)
        {
            if (floor != null && floor.IsAlive) VfxPlayer.SetControlPointValue(floor, 4, floorCol);
            if (wallL != null && wallL.IsAlive)
            {
                VfxPlayer.SetControlPointValue(wallL, 4, wallCol);
                VfxPlayer.SetControlPointValue(wallL, 5, edgeCol);
            }
            if (wallR != null && wallR.IsAlive)
            {
                VfxPlayer.SetControlPointValue(wallR, 4, wallCol);
                VfxPlayer.SetControlPointValue(wallR, 5, edgeCol);
            }
            if (tip != null && tip.IsAlive) VfxPlayer.SetControlPointValue(tip, 5, edgeCol);
        }

        void SyncBillyThundererMarkFx(Entry e, Unit unit, bool hidden)
        {
            var mark = !hidden && unit != null && unit.IsAlive ? BillyThundererMarkModifier.Of(unit) : null;
            if (mark == null)
            {
                if (unit != null && billyHoleMarks.TryGetValue(unit.Id, out var prev))
                {
                    if (prev.Fx != null && prev.Fx.IsAlive) prev.Fx.Stop();
                    billyHoleMarks.Remove(unit.Id);
                }
                return;
            }

            if (!billyHoleMarks.TryGetValue(unit.Id, out var state))
                billyHoleMarks[unit.Id] = state = new BillyHoleMarkState();

            byte holes = (byte)Mathf.Clamp(mark.Holes, 1, 3);
            var hitPos = HitPos(e, 1.0f);
            if (state.Holes != holes || state.Fx == null || !state.Fx.IsAlive)
            {
                if (state.Fx != null && state.Fx.IsAlive) state.Fx.Destroy();
                string path = holes == 1 ? AbilityVisual.BillyComboMark1Fx
                    : holes == 2 ? AbilityVisual.BillyComboMark2Fx
                    : AbilityVisual.BillyComboMark3Fx;
                state.Fx = VfxPlayer.Play(path, hitPos, Quaternion.identity);
                state.Fx?.BindClock(unit.Id);
                state.Holes = holes;
            }
            if (state.Fx != null && state.Fx.IsAlive)
            {
                state.Fx.Hidden = hidden;
                state.Fx.SetControlPoint(0, hitPos, Quaternion.identity);
            }
        }

        void ClearBillyWorldFx()
        {
            foreach (var kv in billyHoleMarks)
                if (kv.Value?.Fx != null && kv.Value.Fx.IsAlive) kv.Value.Fx.Destroy();
            billyHoleMarks.Clear();
            for (int i = 0; i < billyCasings.Count; i++)
                billyCasings[i].Fx?.Destroy();
            billyCasings.Clear();
            ClearBilly3pSlashFx();
            ClearBillyBulletTrails();
        }
    }
}
