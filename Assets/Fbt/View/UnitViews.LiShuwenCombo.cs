using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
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
            var rot = WorldScale.ToRotation(unit.Facing, e.Transform.rotation);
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

            bool destroyChargeOnEnd = hidden || !unit.IsAlive;
            var groundPos = e.Transform != null ? e.Transform.position : Vector3.zero;
            if (charging)
                groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
            var rot = e.Transform != null ? e.Transform.rotation : Quaternion.identity;

            SyncLoopEffect(ref lv.ComboGatherFx, charging, AbilityVisual.LiShuwenComboGatherEffect, unit.Id,
                groundPos, rot, destroyOnEnd: destroyChargeOnEnd, onSpawn: fx => fx.SetSequence(0));
            if (charging && lv.ComboGatherFx != null)
                lv.ComboGatherFx.SetUniformScale(Mathf.Lerp(0.50f, 0.78f, Mathf.Clamp01(combo.CastFraction(unit))));

            if (lv.ComboTakeoffFx != null)
            {
                if (lv.ComboTakeoffFx.IsAlive) lv.ComboTakeoffFx.Destroy();
                lv.ComboTakeoffFx = null;
            }

            var dragonAuraPos = groundPos + Vector3.up * LiShuwenComboDragonAuraHeightOffset;
            SyncLoopEffect(ref lv.ComboDragonAuraFx, charging, AbilityVisual.LiShuwenComboDragonAuraEffect, unit.Id,
                dragonAuraPos, Quaternion.identity, destroyOnEnd: destroyChargeOnEnd || inDash, onSpawn: fx => fx.SetSequence(0));
            if (charging && lv.ComboDragonAuraFx != null)
            {
                lv.ComboDragonAuraFx.Scale = LiShuwenComboDragonAuraScale;
                lv.ComboDragonAuraFx.SetTint(Color.white);
                lv.ComboDragonAuraFx.TimeScale = unit.TimeScale * LiShuwenComboDragonAuraSpeed;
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
                    SpawnAfterimage(prefab, e.Transform.position, e.Transform.rotation, "wuerda", clipTime, entryIndex, unit.TimeScale,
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
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.20f, Wc3ChestEffectScale * 1.35f);
                    PlaySound(targetEntry, LiShuwenEHitSound);
                    PlaySound(targetEntry, LiShuwenFHitSound);
                }
                if (own && !hidden)
                    FollowCamera.Shake(14.0f, 0.35f);
            }
        }
    }
}
