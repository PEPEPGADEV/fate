using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        struct LiShuwenTrailState
        {
            public Vector3 LastPos;
            public bool Active;

            public void Reset() => Active = false;
        }

        void StepLiShuwenAfterimageTrail(
            ref LiShuwenTrailState trail,
            Entry e,
            int entryIndex,
            Unit unit,
            Vector3 currentPos,
            Quaternion rot,
            string clip,
            float clipTime,
            float spacing,
            float startAlpha,
            float fadeDelay,
            float fadeDuration,
            Color tint,
            Color glow,
            bool hideWithOwner = true,
            float freezeDuration = 0f,
            int maxSpawnsPerFrame = 3)
        {
            if (!trail.Active)
            {
                trail.LastPos = currentPos;
                trail.Active = true;
                return;
            }
            var delta = currentPos - trail.LastPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < spacing) return;

            var stepDir = delta / dist;
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            int spawns = 0;
            while (dist >= spacing && spawns < maxSpawnsPerFrame)
            {
                var ghostPos = trail.LastPos;
                ghostPos.y = WorldScale.GroundY(ghostPos.x, ghostPos.z);
                SpawnIkkiAfterimage(prefab, ghostPos, rot, clip, clipTime, entryIndex, unit.TimeScale,
                    animRate: 0f, freezeDuration: freezeDuration, startAlpha: startAlpha,
                    fadeDelay: fadeDelay, fadeDuration: fadeDuration, tint: tint, glow: glow,
                    hideWithOwner: hideWithOwner);
                trail.LastPos += stepDir * spacing;
                trail.LastPos.y = WorldScale.GroundY(trail.LastPos.x, trail.LastPos.z);
                dist -= spacing;
                spawns++;
            }
            if (dist >= spacing)
            {
                trail.LastPos = currentPos - stepDir * spacing;
                trail.LastPos.y = WorldScale.GroundY(trail.LastPos.x, trail.LastPos.z);
            }
        }

        const float LiShuwenComboDragonAuraHeightOffset = 0.75f;
        const float LiShuwenComboDragonAuraScale = 1.35f;
        const float LiShuwenComboDragonAuraSpeed = 1.35f;
        const float LiShuwenComboDragonDashLingerSeconds = 0.22f;
        const float LiShuwenComboDragonDashHeightOffset = 0.95f;
        const float LiShuwenComboDragonDashScale = 1.50f;
        const float LiShuwenComboThrustHeightOffset = 1.00f;
        const float LiShuwenComboThrustScale = 1.65f;
        // Adaptive Harmony/Destruction Q palette (dragon, takeoff fan, and dash afterimages only):
        // sapphire-azure when Harmony > Destruction (or Red #2 Path of Harmony), crimson when Destruction >= Harmony (or Red #1).
        const float LiShuwenHarmonyDragonHueShift = 0.59f;
        static readonly Color LiShuwenHarmonyDragonPreTint = new Color(1.0f, 0.72f, 0.66f, 1f);
        static readonly Color LiShuwenHarmonyAfterimageGlow = new Color(0.45f, 0.78f, 1.35f, 0.68f);
        static readonly Color LiShuwenDestructionAfterimageGlow = new Color(1.32f, 0.36f, 0.24f, 0.68f);

        internal static bool IsLiShuwenHarmonyDominant(Unit unit)
        {
            if (unit == null || unit.Loadout != Loadouts.LiShuwen) return false;
            if (LiShuwenTalents.HasLethalShadow(unit)) return false;
            if (LiShuwenTalents.HasGrandmasterFlow(unit)) return true;
            var d = LiShuwenD.Of(unit);
            return d != null && d.Harmony > d.Destruction + 1e-3f;
        }

        void ShowLiShuwenComboThrust(Entry e, Unit unit, bool harmonyBlue = false)
        {
            if (e.Transform == null) return;
            var rot = WorldScale.ToRotation(unit.Facing, e.Transform.rotation);
            var pos = e.Transform.position;
            pos.y = WorldScale.GroundY(pos.x, pos.z) + LiShuwenComboThrustHeightOffset;
            var thrust = SpawnTimed(AbilityVisual.LiShuwenComboThrustEffect, unit, -1, null, 2.20f, pos, rot);
            if (thrust != null)
            {
                thrust.Scale = LiShuwenComboThrustScale;
                if (harmonyBlue) thrust.SetHueShift(LiShuwenHarmonyDragonHueShift);
                thrust.SetSequence(0);
            }
        }

        void ShowLiShuwenQ(Entry e, int entryIndex, LiShuwenLoadoutView lv, Unit unit, LiShuwenQ q, bool hidden, bool sameTeam)
        {
            bool charging = unit.IsAlive && !hidden && unit.Casting == q && e.Transform != null;
            float chargeProgress = charging ? q.Progress(unit) : 0f;
            if (charging && sameTeam)
            {
                float curDist = q.MinDashDistance + (q.MaxDashDistance - q.MinDashDistance) * chargeProgress;
                var dir = Simulation.SafeForward(unit);
                var startG = new Vector3(
                    e.Transform.position.x,
                    WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z),
                    e.Transform.position.z);
                var maxEndG = WorldScale.ToWorld(unit.Position + dir * q.MaxDashDistance);
                var curEndG = WorldScale.ToWorld(unit.Position + dir * curDist);
                float corridorW = q.HitRadius * 2f;

                bool destruction = LiShuwenTalents.HasLethalShadow(unit);
                bool harmony = LiShuwenTalents.HasGrandmasterFlow(unit);
                Color maxBase = destruction ? new Color(0.92f, 0.14f, 0.22f, 0.24f)
                    : harmony ? new Color(0.28f, 0.80f, 0.96f, 0.24f)
                    : new Color(0.92f, 0.76f, 0.34f, 0.24f);
                Color maxGlow = destruction ? new Color(1.90f, 0.24f, 0.34f, 0.36f)
                    : harmony ? new Color(0.55f, 1.55f, 2.00f, 0.36f)
                    : new Color(1.85f, 1.48f, 0.52f, 0.36f);
                Color curBase = destruction ? new Color(0.96f, 0.14f, 0.24f, 0.62f)
                    : harmony ? new Color(0.32f, 0.88f, 1.00f, 0.60f)
                    : new Color(0.98f, 0.82f, 0.38f, 0.60f);
                Color curGlow = destruction ? new Color(2.70f, 0.32f, 0.44f, 0.86f)
                    : harmony ? new Color(0.75f, 2.10f, 2.55f, 0.84f)
                    : new Color(2.55f, 2.00f, 0.72f, 0.84f);

                PushGroundCorridorDecal(startG, maxEndG, corridorW, maxBase, maxGlow, dashed: true);
                PushGroundCorridorDecal(startG, curEndG, corridorW, curBase, curGlow, dashed: false);
                PushAoeZoneDecal(curEndG, q.HitRadius, curBase * 0.65f, curGlow * 0.85f, dashed: false);
            }
            DashState qDash = unit.IsAlive && !hidden && e.Transform != null
                && unit.Dash is DashState cDash && cDash.AbilityIndex >= 0 && cDash.AbilityIndex < unit.Abilities.Count
                && unit.Abilities[cDash.AbilityIndex] is LiShuwenQ
                ? cDash : null;
            float dist = qDash != null
                ? q.MinDashDistance + (q.MaxDashDistance - q.MinDashDistance) * q.ChargeFromDash(qDash)
                : q.MaxDashDistance;
            float speed = qDash != null ? qDash.Speed : q.MaxDashSpeed;
            ShowLiShuwenThrustFx(e, entryIndex, lv, unit, charging, chargeProgress, qDash, dist, speed, hidden);
        }

        void HandleLiShuwenQHitCue(Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (LiShuwenQ.TryDecodeWallHitCue(ev.SecondaryId, out int wallTargetId))
            {
                SpawnLiShuwenEWallHit(boundClient?.World, unit, wallTargetId);
                if (own && !hidden) FollowCamera.Shake(7.5f, 0.18f);
                return;
            }
            LiShuwenQ.DecodeHitCue(ev.SecondaryId, out int hitId, out float chargeFrac);
            if (unit.IsAlive && !hidden && e.Animation != null && e.Animation["wuerda"] is AnimationState hitSt && hitSt.time < LiShuwenComboThrustClipTime)
            {
                hitSt.time = LiShuwenComboThrustClipTime;
                e.Bodygroups?.ApplyAt(hitSt.clip, LiShuwenComboThrustClipTime);
                e.Animation.Sample();
            }
            float scaleMult = Mathf.Lerp(0.90f, 1.30f, chargeFrac);
            Entry targetEntry = hitId >= 0 && hitId < entries.Count ? entries[hitId] : null;
            bool victimVisible = targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf;
            if (!hidden)
            {
                SpawnLiShuwenEHit(e, unit, hitId, scaleMult: scaleMult);
                PlaySound(e, LiShuwenFHitSound);
            }
            else if (victimVisible)
            {
                SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.20f, Wc3ChestEffectScale * scaleMult);
                PlaySound(targetEntry, LiShuwenEHitSound);
                PlaySound(targetEntry, LiShuwenFHitSound);
            }
            if (own && !hidden)
                FollowCamera.Shake(Mathf.Lerp(6.5f, 12.0f, chargeFrac), Mathf.Lerp(0.16f, 0.30f, chargeFrac));
        }

        void ShowLiShuwenThrustFx(Entry e, int entryIndex, LiShuwenLoadoutView lv, Unit unit, bool charging,
            float chargeFrac, DashState thrustDash, float dashDistance, float dashSpeed, bool hidden)
        {
            bool inDash = thrustDash != null;
            if (charging) lv.ComboDragonBlue = IsLiShuwenHarmonyDominant(unit);
            else if (inDash && (lv.ComboDragonDashFx == null || !lv.ComboDragonDashFx.IsAlive || lv.ComboDragonDashStopped))
                lv.ComboDragonBlue = IsLiShuwenHarmonyDominant(unit);
            bool blueDragon = lv.ComboDragonBlue;
            float dragonHue = blueDragon ? LiShuwenHarmonyDragonHueShift : 0f;
            var dragonBaseTint = blueDragon ? LiShuwenHarmonyDragonPreTint : Color.white;

            bool destroyChargeOnEnd = hidden || !unit.IsAlive;
            var groundPos = e.Transform != null ? e.Transform.position : Vector3.zero;
            if (charging)
                groundPos.y = WorldScale.GroundY(groundPos.x, groundPos.z);
            var rot = e.Transform != null ? e.Transform.rotation : Quaternion.identity;

            SyncLoopEffect(ref lv.ComboGatherFx, charging, AbilityVisual.LiShuwenComboGatherEffect, unit.Id,
                groundPos, rot, destroyOnEnd: destroyChargeOnEnd, onSpawn: fx => fx.SetSequence(0));
            if (charging && lv.ComboGatherFx != null)
                lv.ComboGatherFx.SetUniformScale(Mathf.Lerp(0.50f, 0.78f, Mathf.Clamp01(chargeFrac)));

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
                lv.ComboDragonAuraFx.SetTint(dragonBaseTint);
                lv.ComboDragonAuraFx.SetHueShift(dragonHue);
                lv.ComboDragonAuraFx.TimeScale = unit.TimeScale * LiShuwenComboDragonAuraSpeed;
            }

            if (inDash)
            {
                var dashPos = e.Transform.position;
                dashPos.y = WorldScale.GroundY(dashPos.x, dashPos.z) + LiShuwenComboDragonDashHeightOffset;
                var dashRot = e.Transform.rotation;
                float distRem = System.Numerics.Vector2.Distance(unit.Position, thrustDash.Destination);
                float distFrac = dashDistance > 1e-3f ? 1f - Mathf.Clamp01(distRem / dashDistance) : 1f;
                float expectedDur = dashSpeed > 1e-3f ? dashDistance / dashSpeed : 0.30f;
                float timeFrac = expectedDur > 1e-3f ? Mathf.Clamp01(thrustDash.Elapsed / expectedDur) : 1f;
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
                    lv.ComboDragonDashFx.SetTint(new Color(dragonBaseTint.r, dragonBaseTint.g, dragonBaseTint.b, dashAlpha));
                    lv.ComboDragonDashFx.SetHueShift(dragonHue);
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
                StepLiShuwenAfterimageTrail(ref lv.ComboTrail, e, entryIndex, unit, e.Transform.position, e.Transform.rotation,
                    "wuerda", clipTime, LiShuwenComboAfterimageSpacing, startAlpha: 0.50f, fadeDelay: 0.08f, fadeDuration: 0.30f,
                    tint: LiShuwenAfterimageTint, glow: blueDragon ? LiShuwenHarmonyAfterimageGlow : LiShuwenDestructionAfterimageGlow);
            }
            else
            {
                lv.ComboTrail.Reset();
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
                        lv.ComboDragonDashFx.SetTint(new Color(dragonBaseTint.r, dragonBaseTint.g, dragonBaseTint.b, alpha));
                        lv.ComboDragonDashFx.SetHueShift(dragonHue);
                        lv.ComboDragonDashFx.TimeScale = unit.TimeScale * Mathf.Lerp(1.0f, 2.2f, u);
                        if (alpha <= 0.02f || lv.ComboDragonDashLinger <= 0f)
                            lv.StopComboDragonDashFx();
                    }
                }
            }
        }
    }
}
