using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // ktp clip (fbx 30 fps, 3.533s, wrapMode Loop):
        //   0.00..0.20s  = low wide Bajiquan stance, both palms drawn back beside chest
        //   0.20..0.33s  = explosive two-handed forward double-palm thrust (rH/lH.z: 0.18 -> 0.64)
        //   0.33..0.78s  = held full double-palm extension (drops right hand after 0.80s)
        internal const string LiShuwenWFinisherClip = "ktp";
        internal const float LiShuwenWFinisherStartTime = 0.02f;
        internal const float LiShuwenWFinisherImpactTime = 0.33f;
        internal const float LiShuwenWFinisherFollowRate = 0.35f;

        internal static (string clip, float startTime, float windupRate, float followRate) ResolveLiShuwenWStrikeClip(
            int animIndex, float windupSeconds)
        {
            if (animIndex == LiShuwenW.FinisherAnimIndex)
            {
                float rate = windupSeconds > 1e-4f
                    ? (LiShuwenWFinisherImpactTime - LiShuwenWFinisherStartTime) / windupSeconds
                    : 1.55f;
                return (LiShuwenWFinisherClip, LiShuwenWFinisherStartTime, rate, LiShuwenWFinisherFollowRate);
            }
            return ResolveLiShuwenRStrikeClip(animIndex, windupSeconds);
        }

        void SpawnLiShuwenWStrikeAfterimage(Entry e, int entryIndex, Unit unit, LiShuwenW wAb, int strikeIndex, bool finisher)
        {
            if (e.Transform == null) return;
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            float windup = finisher ? wAb.FlurryFinisherWindup : wAb.FlurryStrikeWindup;
            int animIndex = finisher ? LiShuwenW.FinisherAnimIndex : wAb.CurrentAnimIndex;
            var (clip, startTime, windupRate, _) = ResolveLiShuwenWStrikeClip(animIndex, windup);
            float impactTime = startTime + windup * windupRate;
            var (startAlpha, fadeDelay, fadeDuration, backOffset, sideOffset) = ResolveLiShuwenRAfterimage(strikeIndex, finisher);
            var pos = e.Transform.position - e.Transform.forward * backOffset + e.Transform.right * sideOffset;
            SpawnIkkiAfterimage(prefab, pos, e.Transform.rotation, clip, impactTime, entryIndex, unit.TimeScale,
                animRate: 0f, freezeDuration: 0f, startAlpha: startAlpha, fadeDelay: fadeDelay, fadeDuration: fadeDuration,
                tint: LiShuwenAfterimageTint, glow: finisher ? LiShuwenFinisherAfterimageGlow : LiShuwenAfterimageGlow);
        }

        bool ShowLiShuwenW(Entry e, int entryIndex, LiShuwenLoadoutView lv, Simulation drawnWorld, Unit unit, LiShuwenW wAb,
            bool usePredicted, bool hidden, bool own)
        {
            if (wAb.StrikeSeq == 0 || (!usePredicted && wAb.StrikeSeq < lv.SeenWStrikeSeq))
                lv.SeenWStrikeSeq = wAb.StrikeSeq;
            if (wAb.StrikeSeq > lv.SeenWStrikeSeq)
            {
                lv.SeenWStrikeSeq = wAb.StrikeSeq;
                if (unit.IsAlive && !hidden && e.Animation != null)
                {
                    bool finisher = wAb.CurrentAnimIndex == LiShuwenW.FinisherAnimIndex;
                    float windup = finisher ? wAb.FlurryFinisherWindup : wAb.FlurryStrikeWindup;
                    var (clip, startTime, windupRate, followRate) = ResolveLiShuwenWStrikeClip(wAb.CurrentAnimIndex, windup);
                    if (e.Animation[clip] is AnimationState state)
                    {
                        state.speed = windupRate * unit.TimeScale;
                        state.time = startTime;
                        e.Bodygroups?.ApplyAt(state.clip, startTime);
                        e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(finisher ? 0.03f : 0.02f, unit.TimeScale));
                        e.Clip = clip;
                        e.ActionBaseRate = windupRate;
                        lv.WStrikeFollowRate = followRate;
                        e.ActionRemaining = finisher ? windup + 0.30f : windup + 0.16f;
                        e.PlayOutRate = -1f;
                    }
                }
            }

            if (wAb.HitSeq == 0 || (!usePredicted && wAb.HitSeq < lv.SeenWHitSeq))
                lv.SeenWHitSeq = wAb.HitSeq;
            if (wAb.HitSeq > lv.SeenWHitSeq)
            {
                lv.SeenWHitSeq = wAb.HitSeq;
                int hitId = wAb.HitTargetId;
                Entry targetEntry = hitId >= 0 && hitId < entries.Count ? entries[hitId] : null;
                bool victimVisible = targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf;

                if (!wAb.LastHitWasFlurry)
                {
                    if (victimVisible)
                        SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.25f);
                    if (!hidden) PlaySound(e, LiShuwenFHitSound);
                    else if (victimVisible) PlaySound(targetEntry, LiShuwenFHitSound);
                }
                else if (wAb.LastHitWasFinisher)
                {
                    if (unit.IsAlive && !hidden && e.Animation != null && e.Animation[LiShuwenWFinisherClip] is AnimationState finSt)
                    {
                        if (finSt.time < LiShuwenWFinisherImpactTime)
                        {
                            finSt.time = LiShuwenWFinisherImpactTime;
                            e.Bodygroups?.ApplyAt(finSt.clip, LiShuwenWFinisherImpactTime);
                            e.Animation.Sample();
                        }
                        finSt.speed = LiShuwenWFinisherFollowRate * unit.TimeScale;
                        e.Clip = LiShuwenWFinisherClip;
                        e.ActionBaseRate = LiShuwenWFinisherFollowRate;
                        e.ActionRemaining = 0.28f;
                        e.PlayOutRate = -1f;
                    }
                    if (!hidden)
                    {
                        SpawnLiShuwenEHit(e, unit, hitId, scaleMult: 1.0f);
                        PlaySound(e, LiShuwenFHitSound);
                        SpawnLiShuwenWStrikeAfterimage(e, entryIndex, unit, wAb, wAb.LastHitStrikeIndex, finisher: true);
                    }
                    else if (victimVisible)
                    {
                        SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.25f);
                        PlaySound(targetEntry, LiShuwenEHitSound);
                        PlaySound(targetEntry, LiShuwenFHitSound);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(11.0f, 0.24f);
                }
                else
                {
                    if (victimVisible)
                        SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.20f);
                    string hitSfx = ResolveLiShuwenRHitSound(wAb.LastHitStrikeIndex);
                    if (!hidden)
                    {
                        PlaySound(e, hitSfx);
                        SpawnLiShuwenWStrikeAfterimage(e, entryIndex, unit, wAb, wAb.LastHitStrikeIndex, finisher: false);
                    }
                    else if (victimVisible)
                    {
                        PlaySound(targetEntry, hitSfx);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(5.0f, 0.10f);
                }
            }

            if (wAb.WallHitSeq == 0 || (!usePredicted && wAb.WallHitSeq < lv.SeenWWallHitSeq))
                lv.SeenWWallHitSeq = wAb.WallHitSeq;
            if (wAb.WallHitSeq > lv.SeenWWallHitSeq)
            {
                lv.SeenWWallHitSeq = wAb.WallHitSeq;
                SpawnLiShuwenEWallHit(drawnWorld, unit, wAb.WallHitTargetId);
                if (own && !hidden) FollowCamera.Shake(7.0f, 0.16f);
            }

            if (wAb.Active && unit.IsAlive)
            {
                if (e.Animation != null && e.Clip != null && e.Animation[e.Clip] is AnimationState st)
                {
                    float rate = wAb.WaitingHit ? e.ActionBaseRate
                        : (wAb.Timer > wAb.FlurryStrikeInterval - LiShuwenRHitstopSeconds ? 0f : lv.WStrikeFollowRate);
                    st.speed = rate * unit.TimeScale;
                }
                return true;
            }
            if (!wAb.Active && e.Clip == LiShuwenWFinisherClip && e.ActionRemaining > 0f && e.ActionBaseRate > LiShuwenWFinisherFollowRate)
                e.ActionBaseRate = LiShuwenWFinisherFollowRate;
            return false;
        }

        const float LiShuwenComboDragonAuraHeightOffset = 0.75f;
        const float LiShuwenComboDragonAuraScale = 1.35f;
        const float LiShuwenComboDragonAuraSpeed = 1.35f;
        const float LiShuwenComboDragonDashLingerSeconds = 0.22f;
        const float LiShuwenComboDragonDashHeightOffset = 0.95f;
        const float LiShuwenComboDragonDashScale = 1.50f;
        const float LiShuwenComboThrustHeightOffset = 1.00f;
        const float LiShuwenComboThrustScale = 1.65f;

        void ShowLiShuwenComboThrust(Entry e, Unit unit)
        {
            if (e.Transform == null) return;
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
            var pos = e.Transform.position;
            pos.y = WorldScale.GroundY(pos.x, pos.z) + LiShuwenComboThrustHeightOffset;
            var thrust = SpawnTimed(AbilityVisual.LiShuwenComboThrustEffect, unit, -1, null, 2.20f, pos, rot);
            if (thrust != null)
            {
                thrust.Scale = LiShuwenComboThrustScale;
                thrust.SetSequence(0);
            }
        }

        void ShowLiShuwenCombo(Entry e, int entryIndex, LiShuwenLoadoutView lv, Unit unit, LiShuwenCombo combo,
            bool usePredicted, bool hidden, bool own)
        {
            bool charging = unit.IsAlive && !hidden && unit.Casting == combo && e.Transform != null;
            DashState comboDash = unit.IsAlive && !hidden && e.Transform != null
                && unit.Dash is DashState cDash && cDash.AbilityIndex >= 0 && cDash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[cDash.AbilityIndex] is LiShuwenCombo
                ? cDash : null;
            bool inDash = comboDash != null;

            if (charging)
            {
                float p = Mathf.Clamp01(combo.CastFraction(unit));
                var groundPos = e.Transform.position;
                groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
                var gatherPos = groundPos;
                var rot = e.Transform.rotation;

                if (lv.ComboGatherFx == null || !lv.ComboGatherFx.IsAlive)
                {
                    lv.ComboGatherFx = VfxPlayer.Play(AbilityVisual.LiShuwenComboGatherEffect, gatherPos, rot);
                    if (lv.ComboGatherFx != null)
                    {
                        lv.ComboGatherFx.BindClock(unit.Id);
                        lv.ComboGatherFx.SetSequence(0);
                    }
                }
                if (lv.ComboGatherFx != null)
                {
                    lv.ComboGatherFx.SetControlPoint(0, gatherPos, rot);
                    lv.ComboGatherFx.Scale = Mathf.Lerp(0.50f, 0.78f, p);
                }

                // Temporarily hidden per design request (keep asset intact for optional later re-enable).
                if (lv.ComboTakeoffFx != null)
                {
                    if (lv.ComboTakeoffFx.IsAlive) lv.ComboTakeoffFx.Destroy();
                    lv.ComboTakeoffFx = null;
                }

                var dragonAuraPos = groundPos + Vector3.up * LiShuwenComboDragonAuraHeightOffset;
                if (lv.ComboDragonAuraFx == null || !lv.ComboDragonAuraFx.IsAlive)
                {
                    lv.ComboDragonAuraFx = VfxPlayer.Play(AbilityVisual.LiShuwenComboDragonAuraEffect, dragonAuraPos, Quaternion.identity);
                    if (lv.ComboDragonAuraFx != null)
                    {
                        lv.ComboDragonAuraFx.BindClock(unit.Id);
                        lv.ComboDragonAuraFx.SetSequence(0);
                    }
                }
                if (lv.ComboDragonAuraFx != null)
                {
                    lv.ComboDragonAuraFx.SetControlPoint(0, dragonAuraPos, Quaternion.identity);
                    lv.ComboDragonAuraFx.Scale = LiShuwenComboDragonAuraScale;
                    lv.ComboDragonAuraFx.SetTint(Color.white);
                    lv.ComboDragonAuraFx.TimeScale = unit.TimeScale * LiShuwenComboDragonAuraSpeed;
                }
            }
            else if (lv.ComboGatherFx != null || lv.ComboTakeoffFx != null || lv.ComboDragonAuraFx != null)
            {
                // Destroy circling dragon immediately on dash handoff so it seamlessly transforms into the attacking dash dragon.
                lv.StopComboChargeFx(destroy: hidden || !unit.IsAlive, destroyDragon: inDash);
            }

            if (inDash)
            {
                var dashPos = e.Transform.position;
                dashPos.y = WorldScale.GroundY(dashPos.x, dashPos.z) + LiShuwenComboDragonDashHeightOffset;
                var dashRot = e.Transform.rotation;
                float distRem = System.Numerics.Vector2.Distance(unit.Position, comboDash.Destination);
                float distFrac = combo.DashDistance > 1e-3f ? 1f - Mathf.Clamp01(distRem / combo.DashDistance) : 1f;
                float expectedDur = combo.DashSpeed > 1e-3f ? combo.DashDistance / combo.DashSpeed : 0.30f;
                float timeFrac = expectedDur > 1e-3f ? Mathf.Clamp01(comboDash.Elapsed / expectedDur) : 1f;
                float dashProgress = Mathf.Clamp01(Mathf.Max(distFrac, timeFrac));
                float dashAlpha = Mathf.Clamp01(1f - dashProgress);

                if (lv.ComboDragonDashFx == null || !lv.ComboDragonDashFx.IsAlive || lv.ComboDragonDashStopped)
                {
                    lv.StopComboDragonDashFx();
                    if (dashAlpha > 0.02f)
                    {
                        lv.ComboDragonDashFx = VfxPlayer.Play(AbilityVisual.LiShuwenComboDragonDashEffect, dashPos, dashRot);
                        if (lv.ComboDragonDashFx != null)
                        {
                            lv.ComboDragonDashFx.BindClock(unit.Id);
                            lv.ComboDragonDashFx.SetSequence(0);
                        }
                    }
                }
                if (lv.ComboDragonDashFx != null)
                {
                    lv.ComboDragonDashFx.SetControlPoint(0, dashPos, dashRot);
                    lv.ComboDragonDashFx.Scale = LiShuwenComboDragonDashScale;
                    lv.ComboDragonDashFx.SetTint(new Color(1f, 1f, 1f, dashAlpha));
                    lv.ComboDragonDashFx.TimeScale = unit.TimeScale * 2.2f;
                    if (dashAlpha <= 0.02f)
                        lv.StopComboDragonDashFx();
                }
                lv.ComboDragonDashPos = dashPos;
                lv.ComboDragonDashDir = e.Transform.forward.sqrMagnitude > 1e-6f ? e.Transform.forward.normalized : Vector3.forward;
                lv.ComboDragonDashRot = dashRot;
                lv.ComboDragonDashAlpha = dashAlpha;
                lv.ComboDragonDashLinger = LiShuwenComboDragonDashLingerSeconds * dashAlpha;
                lv.ComboDragonDashStopped = false;

                float clipTime = e.Animation != null && e.Animation["wuerda"] is AnimationState ws
                    ? Mathf.Max(ws.time, LiShuwenComboThrustClipTime)
                    : LiShuwenComboThrustClipTime;
                bool spawnNow = lv.ComboAfterimageAccum < 0f;
                if (spawnNow) lv.ComboAfterimageAccum = 0f;
                else lv.ComboAfterimageAccum += frameDt * unit.TimeScale;
                if (spawnNow || lv.ComboAfterimageAccum >= LiShuwenComboAfterimageInterval)
                {
                    lv.ComboAfterimageAccum %= LiShuwenComboAfterimageInterval;
                    var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                    SpawnIkkiAfterimage(prefab, e.Transform.position, e.Transform.rotation, "wuerda", clipTime, entryIndex, unit.TimeScale,
                        animRate: 0f, freezeDuration: 0f, startAlpha: 0.56f, fadeDelay: 0.12f, fadeDuration: 0.34f,
                        tint: LiShuwenAfterimageTint, glow: LiShuwenFinisherAfterimageGlow);
                }
            }
            else
            {
                lv.ComboAfterimageAccum = -1f;
                if (lv.ComboDragonDashFx != null)
                {
                    if (hidden || !unit.IsAlive || !lv.ComboDragonDashFx.IsAlive || lv.ComboDragonDashLinger <= 0f || lv.ComboDragonDashAlpha <= 0.04f)
                    {
                        lv.StopComboDragonDashFx();
                    }
                    else
                    {
                        float dt = frameDt * unit.TimeScale;
                        lv.ComboDragonDashLinger = Mathf.Max(0f, lv.ComboDragonDashLinger - dt);
                        float totalLinger = Mathf.Max(0.01f, LiShuwenComboDragonDashLingerSeconds * lv.ComboDragonDashAlpha);
                        float u = Mathf.Clamp01(lv.ComboDragonDashLinger / totalLinger);
                        float alpha = lv.ComboDragonDashAlpha * u;
                        float surgeSpeed = 6.0f * u * u;
                        lv.ComboDragonDashPos += lv.ComboDragonDashDir * (surgeSpeed * dt);
                        lv.ComboDragonDashPos.y = WorldScale.GroundY(lv.ComboDragonDashPos.x, lv.ComboDragonDashPos.z) + LiShuwenComboDragonDashHeightOffset;
                        lv.ComboDragonDashFx.SetControlPoint(0, lv.ComboDragonDashPos, lv.ComboDragonDashRot);
                        lv.ComboDragonDashFx.SetTint(new Color(1f, 1f, 1f, alpha));
                        lv.ComboDragonDashFx.TimeScale = unit.TimeScale * Mathf.Lerp(1.0f, 2.2f, u);
                        if (alpha <= 0.02f || lv.ComboDragonDashLinger <= 0f)
                            lv.StopComboDragonDashFx();
                    }
                }
            }

            if (combo.HitSeq == 0 || (!usePredicted && combo.HitSeq < lv.SeenComboHitSeq))
                lv.SeenComboHitSeq = combo.HitSeq;
            if (combo.HitSeq > lv.SeenComboHitSeq)
            {
                lv.SeenComboHitSeq = combo.HitSeq;
                if (unit.IsAlive && !hidden && e.Animation != null && e.Animation["wuerda"] is AnimationState hitSt && hitSt.time < LiShuwenComboThrustClipTime)
                {
                    hitSt.time = LiShuwenComboThrustClipTime;
                    e.Bodygroups?.ApplyAt(hitSt.clip, LiShuwenComboThrustClipTime);
                    e.Animation.Sample();
                }
                int hitId = combo.HitTargetId;
                Entry targetEntry = hitId >= 0 && hitId < entries.Count ? entries[hitId] : null;
                bool victimVisible = targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf;
                if (!hidden)
                {
                    SpawnLiShuwenEHit(e, unit, hitId, scaleMult: 1.35f);
                    PlaySound(e, LiShuwenFHitSound);
                }
                else if (victimVisible)
                {
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.20f, 1.60f * 1.35f);
                    PlaySound(targetEntry, LiShuwenEHitSound);
                    PlaySound(targetEntry, LiShuwenFHitSound);
                }
                if (own && !hidden)
                    FollowCamera.Shake(14.0f, 0.35f);
            }
        }
    }
}
