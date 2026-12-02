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
    }
}
