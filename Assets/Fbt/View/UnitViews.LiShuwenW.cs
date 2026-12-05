using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenWCloneState
        {
            public LiShuwenECloneRig Rig;
            public string Clip;
            public float ClipTime;
            public float ClipRate;
            public float Alpha;
            public float HoldRemaining;
            public float FadeRemaining;
            public Vector3 RenderPos;
            public Quaternion RenderRot = Quaternion.identity;
            public bool HasPos;
            public bool WasActive;

            public void Hide()
            {
                HoldRemaining = 0f;
                FadeRemaining = 0f;
                Alpha = 0f;
                HasPos = false;
                WasActive = false;
                if (Rig?.Root != null && Rig.Root.activeSelf)
                    Rig.Root.SetActive(false);
            }

            public void Cleanup()
            {
                if (Rig?.Root != null)
                {
                    if (Application.isPlaying) Destroy(Rig.Root);
                    else DestroyImmediate(Rig.Root);
                }
                Rig = null;
                Hide();
            }
        }

        const float LiShuwenWCloneMaxAlpha = 0.82f;
        const float LiShuwenWCloneHoldSeconds = 0.14f;
        const float LiShuwenWCloneFadeSeconds = 0.22f;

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

        void SpawnLiShuwenWDepartureAfterimage(Entry e, int entryIndex, Unit unit, Vector3 oldPos, Quaternion oldRot, string clip, float clipTime)
        {
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            if (prefab == null || string.IsNullOrEmpty(clip)) return;
            SpawnIkkiAfterimage(prefab, oldPos, oldRot, clip, clipTime, entryIndex, unit.TimeScale,
                animRate: 0f, freezeDuration: 0f, startAlpha: 0.45f, fadeDelay: 0.06f, fadeDuration: 0.20f,
                tint: Color.white, glow: Color.clear, hideWithOwner: false);
        }

        bool ShowLiShuwenW(Entry e, int entryIndex, LiShuwenLoadoutView lv, Simulation drawnWorld, Unit unit, LiShuwenW wAb,
            bool usePredicted, bool hidden, bool own)
        {
            var wc = lv.WClone;
            bool cloneVisible = wAb.Active
                ? (!hidden || IsPointVisible(wAb.ClonePos))
                : (!hidden || (wc.HasPos && IsPointVisible(WorldScale.ToSim(wc.RenderPos))));

            if (wAb.StrikeSeq == 0 || (!usePredicted && wAb.StrikeSeq < lv.SeenWStrikeSeq))
                lv.SeenWStrikeSeq = wAb.StrikeSeq;
            if (wAb.StrikeSeq > lv.SeenWStrikeSeq)
            {
                lv.SeenWStrikeSeq = wAb.StrikeSeq;
                bool finisher = wAb.CurrentAnimIndex == LiShuwenW.FinisherAnimIndex;
                float windup = finisher ? wAb.FlurryFinisherWindup : wAb.FlurryStrikeWindup;
                var (clip, startTime, windupRate, followRate) = ResolveLiShuwenWStrikeClip(wAb.CurrentAnimIndex, windup);
                var nextPos = WorldScale.ToWorld(wAb.ClonePos);
                if (finisher && wc.HasPos && Vector3.Distance(wc.RenderPos, nextPos) > 1.20f)
                {
                    if (cloneVisible)
                    {
                        SpawnLiShuwenWDepartureAfterimage(e, entryIndex, unit, wc.RenderPos, wc.RenderRot, wc.Clip, wc.ClipTime);
                        PlayPositionalSound(LiShuwenRTeleportSound, nextPos, unit.TimeScale, unit.Id);
                    }
                    wc.RenderPos = nextPos;
                }
                wc.Clip = clip;
                wc.ClipTime = startTime;
                wc.ClipRate = windupRate;
                lv.WStrikeFollowRate = followRate;
                wc.HoldRemaining = 0f;
                wc.FadeRemaining = 0f;
                if (!wc.HasPos)
                {
                    wc.RenderPos = nextPos;
                    wc.Alpha = 0.25f;
                }
                wc.RenderRot = WorldScale.ToRotation(wAb.StrikeAxis, wc.RenderRot);
                wc.HasPos = true;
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
                    var hitWorld = WorldScale.ToWorld(wAb.HitPos);
                    var dir3 = wAb.StrikeAxis.LengthSquared() > 1e-6f
                        ? new Vector3(wAb.StrikeAxis.X, 0f, wAb.StrikeAxis.Y).normalized
                        : (wc.RenderRot * Vector3.forward);
                    wc.RenderPos = hitWorld;
                    wc.RenderRot = WorldScale.ToRotation(wAb.StrikeAxis, wc.RenderRot);
                    wc.HasPos = true;
                    wc.Clip = LiShuwenWFinisherClip;
                    if (wc.ClipTime < LiShuwenWFinisherImpactTime) wc.ClipTime = LiShuwenWFinisherImpactTime;
                    wc.ClipRate = LiShuwenWFinisherFollowRate;
                    wc.HoldRemaining = LiShuwenWCloneHoldSeconds;
                    wc.FadeRemaining = LiShuwenWCloneFadeSeconds;

                    if (cloneVisible || victimVisible)
                    {
                        SpawnLiShuwenEHitAt(null, unit, hitWorld, dir3, hitId, scaleMult: 0.96f);
                        if (targetEntry != null) PlaySound(targetEntry, LiShuwenFHitSound);
                        else PlayPositionalSound(LiShuwenFHitSound, hitWorld, unit.TimeScale, unit.Id);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(8.5f, 0.20f);
                }
                else
                {
                    var hitWorld = WorldScale.ToWorld(wAb.HitPos);
                    wc.RenderPos = hitWorld;
                    wc.RenderRot = WorldScale.ToRotation(wAb.StrikeAxis, wc.RenderRot);
                    wc.HasPos = true;
                    if (victimVisible)
                        SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.15f);
                    string hitSfx = ResolveLiShuwenRHitSound(wAb.LastHitStrikeIndex);
                    if (victimVisible) PlaySound(targetEntry, hitSfx, 0.85f);
                    else if (cloneVisible) PlayPositionalSound(hitSfx, hitWorld, unit.TimeScale, unit.Id);
                    if (own && !hidden)
                        FollowCamera.Shake(3.8f, 0.08f);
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

            float dt = frameDt * unit.TimeScale;
            if (wAb.Active)
            {
                var targetWorld = WorldScale.ToWorld(wAb.ClonePos);
                wc.RenderPos = wc.HasPos && dt > 0f
                    ? Vector3.Lerp(wc.RenderPos, targetWorld, Mathf.Clamp01(frameDt * 28f))
                    : targetWorld;
                wc.RenderPos.y = WorldScale.GroundY(wc.RenderPos.x, wc.RenderPos.z);
                wc.RenderRot = WorldScale.ToRotation(wAb.StrikeAxis, wc.RenderRot);
                wc.HasPos = true;
                wc.Alpha = Mathf.MoveTowards(wc.Alpha, LiShuwenWCloneMaxAlpha, frameDt * 12f);

                float rate = wAb.WaitingHit ? wc.ClipRate
                    : (wAb.Timer > wAb.FlurryStrikeInterval - LiShuwenRHitstopSeconds ? 0f : lv.WStrikeFollowRate);
                wc.ClipTime += dt * rate;

                if (cloneVisible)
                {
                    var rig = EnsureLiShuwenCloneRig(ref wc.Rig, e, "LiShuwen W Clone");
                    SampleAndTintLiShuwenClone(rig, wc.Clip, wc.RenderPos, wc.RenderRot, wc.ClipTime, wc.Alpha);
                }
                else if (wc.Rig?.Root != null && wc.Rig.Root.activeSelf)
                {
                    wc.Rig.Root.SetActive(false);
                }
                wc.WasActive = true;
            }
            else
            {
                if (wc.WasActive && wc.HoldRemaining <= 0f && wc.FadeRemaining <= 0f && wc.HasPos)
                {
                    wc.HoldRemaining = 0.06f;
                    wc.FadeRemaining = LiShuwenWCloneFadeSeconds;
                }
                wc.WasActive = false;

                if (wc.HoldRemaining > 0f || wc.FadeRemaining > 0f)
                {
                    if (!cloneVisible)
                    {
                        wc.Hide();
                    }
                    else
                    {
                        wc.ClipTime += dt * LiShuwenWFinisherFollowRate;
                        if (wc.HoldRemaining > 0f)
                        {
                            wc.HoldRemaining = Mathf.Max(0f, wc.HoldRemaining - dt);
                            wc.Alpha = LiShuwenWCloneMaxAlpha;
                        }
                        else
                        {
                            wc.FadeRemaining = Mathf.Max(0f, wc.FadeRemaining - dt);
                            wc.Alpha = LiShuwenWCloneMaxAlpha * (wc.FadeRemaining / LiShuwenWCloneFadeSeconds);
                        }
                        if (wc.Alpha <= 0.01f)
                            wc.Hide();
                        else
                            SampleAndTintLiShuwenClone(EnsureLiShuwenCloneRig(ref wc.Rig, e, "LiShuwen W Clone"),
                                wc.Clip, wc.RenderPos, wc.RenderRot, wc.ClipTime, wc.Alpha);
                    }
                }
                else if (wc.Rig?.Root != null && wc.Rig.Root.activeSelf)
                {
                    wc.Rig.Root.SetActive(false);
                }
            }

            // Clone performs W flurry independently; never hijack real Li Shuwen's animator.
            return false;
        }
    }
}
