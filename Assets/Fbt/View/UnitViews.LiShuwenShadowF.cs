using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenShadowFState
        {
            public LiShuwenECloneRig Rig;
            public LiShuwenShadowFStage LastStage;
            public float ClipTime = LiShuwenShadowFDashPoseTime;
            public LiShuwenTrailState Trail;
            public float FadeRemaining;
            public Vector3 LastPos;
            public Quaternion LastRot = Quaternion.identity;
            public string LastClip = LiShuwenShadowFClip;
            public float LastClipTime = LiShuwenShadowFDashPoseTime;
            public bool Visible;

            public void Hide()
            {
                LastStage = LiShuwenShadowFStage.None;
                ClipTime = LiShuwenShadowFDashPoseTime;
                Trail.Reset();
                FadeRemaining = 0f;
                LastClip = LiShuwenShadowFClip;
                LastClipTime = LiShuwenShadowFDashPoseTime;
                Visible = false;
                if (Rig?.Root != null && Rig.Root.activeSelf)
                    Rig.Root.SetActive(false);
            }

            public void Cleanup()
            {
                Hide();
                if (Rig?.Root != null)
                {
                    if (Application.isPlaying) Destroy(Rig.Root);
                    else DestroyImmediate(Rig.Root);
                }
                Rig = null;
            }
        }

        // attack_3 (30 fps, 1.367s):
        //   0.36s       = grounded forward punch lunge with trailing back leg (avoids awkward <=0.34s raised front-leg windup)
        //   0.36..0.46s = unfreezes on contact: drives through exact 0.38s full punch extension and holds follow-through (never reaches 0.50s+ arm drop / idle)
        //   0.46..0.47s = holds extended strike pose through dissolve fade so the clone vanishes mid-follow-through
        const string LiShuwenShadowFClip = "attack_3";
        const float LiShuwenShadowFDashPoseTime = 0.36f;
        const float LiShuwenShadowFPointBlankStartTime = 0.36f;
        const float LiShuwenShadowFStrikeRate = 0.45f;
        const float LiShuwenShadowFStrikeMaxTime = 0.46f;
        const float LiShuwenShadowFFadeRate = 0.08f;
        const float LiShuwenShadowFFadeMaxTime = 0.47f;
        const float LiShuwenShadowFFadeSeconds = 0.18f;
        // Spawn trailing afterimages strictly at the previous distance mark (>= 1.25 m behind clone) so they never overlap the clone or its strike.
        const float LiShuwenShadowFTrailSpacing = 1.25f;
        static readonly Color LiShuwenShadowFAfterimageTint = Color.white;
        static readonly Color LiShuwenShadowFAfterimageGlow = Color.clear;

        static void EnsureLiShuwenRedDashClip(Entry e, Unit unit, LiShuwenD dAb)
        {
            var vis = AbilityVisual.For(dAb);
            if (vis?.DashClip == null || e.Animation == null) return;
            if (e.Clip != vis.DashClip || !e.Animation.IsPlaying(vis.DashClip))
            {
                StartDashClip(e, unit, vis);
            }
            else if (e.Animation[vis.DashClip] is AnimationState st)
            {
                st.speed = vis.DashRate * unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
                e.ActionBaseRate = vis.DashRate;
                e.ActionRemaining = float.PositiveInfinity;
                e.PlayOutRate = -1f;
            }
        }

        void ShowLiShuwenShadowF(Entry e, int entryIndex, LiShuwenLoadoutView lv, Simulation drawnWorld, Unit unit, LiShuwenShadowF sf, bool own, Unit viewer)
        {
            var st = lv.ShadowFClone;
            float dt = wasWorldPaused ? 0f : frameDt * unit.TimeScale;

            if (sf.Stage != LiShuwenShadowFStage.None)
            {
                if (sf.Stage == LiShuwenShadowFStage.Dashing)
                {
                    // Fly frozen in the attack_3 full-lunge strike frame; unfreeze seamlessly on contact.
                    st.ClipTime = LiShuwenShadowFDashPoseTime;
                    if (st.LastStage != LiShuwenShadowFStage.Dashing)
                        st.Trail.Reset();
                }
                else
                {
                    if (st.LastStage != LiShuwenShadowFStage.Striking)
                    {
                        st.ClipTime = st.LastStage == LiShuwenShadowFStage.Dashing
                            ? LiShuwenShadowFDashPoseTime
                            : LiShuwenShadowFPointBlankStartTime;
                        st.Trail.Reset();
                    }
                    else
                    {
                        st.ClipTime = Mathf.Min(LiShuwenShadowFStrikeMaxTime, st.ClipTime + dt * LiShuwenShadowFStrikeRate);
                    }
                }

                bool cloneVisible = own || viewer == null || drawnWorld.HasTeamSight(sf.ClonePos, viewer.Team);
                if (!cloneVisible)
                {
                    st.LastStage = sf.Stage;
                    if (st.Rig?.Root != null && st.Rig.Root.activeSelf) st.Rig.Root.SetActive(false);
                    return;
                }

                var rig = EnsureLiShuwenCloneRig(ref st.Rig, e, "LiShuwen ShadowF Clone");
                if (rig == null) return;

                var worldPos = WorldScale.ToWorld(sf.ClonePos);
                var rot = sf.CloneDir.LengthSquared() > 1e-6f
                    ? WorldScale.ToRotation(sf.CloneDir, st.LastRot)
                    : st.LastRot;

                string clip = LiShuwenShadowFClip;
                float alpha;
                if (sf.Stage == LiShuwenShadowFStage.Dashing)
                {
                    alpha = 0.86f;
                    StepLiShuwenAfterimageTrail(ref st.Trail, e, entryIndex, unit, worldPos, rot,
                        clip, LiShuwenShadowFDashPoseTime, LiShuwenShadowFTrailSpacing,
                        startAlpha: 0.38f, fadeDelay: 0.03f, fadeDuration: 0.18f,
                        tint: LiShuwenShadowFAfterimageTint, glow: LiShuwenShadowFAfterimageGlow, hideWithOwner: false);
                }
                else
                {
                    float frac = sf.StrikeDuration > 1e-4f ? Mathf.Clamp01(sf.Timer / sf.StrikeDuration) : 0f;
                    alpha = Mathf.Lerp(0.32f, 0.92f, Mathf.Clamp01(frac / 0.45f));
                }

                st.LastStage = sf.Stage;
                st.LastPos = worldPos;
                st.LastRot = rot;
                st.LastClip = clip;
                st.LastClipTime = st.ClipTime;
                st.FadeRemaining = LiShuwenShadowFFadeSeconds;
                st.Visible = true;
                SampleAndTintLiShuwenClone(rig, clip, worldPos, rot, st.ClipTime, alpha);
                return;
            }

            st.LastStage = LiShuwenShadowFStage.None;
            st.Trail.Reset();
            if (st.Visible && st.FadeRemaining > 0f && st.Rig != null)
            {
                st.FadeRemaining = Mathf.Max(0f, st.FadeRemaining - dt);
                st.LastClipTime = Mathf.Min(LiShuwenShadowFFadeMaxTime, st.LastClipTime + dt * LiShuwenShadowFFadeRate);
                float a = Mathf.Clamp01(st.FadeRemaining / LiShuwenShadowFFadeSeconds) * 0.55f;
                if (a > 0.01f)
                {
                    SampleAndTintLiShuwenClone(st.Rig, st.LastClip, st.LastPos, st.LastRot, st.LastClipTime, a);
                    return;
                }
            }
            st.Hide();
        }

        void HandleLiShuwenShadowFCue(Entry e, LiShuwenLoadoutView lv, Simulation drawnWorld, Unit unit, LiShuwenShadowF sf, in SimEvent ev, bool own, Unit viewer)
        {
            short cue = (short)ev.SecondaryId;
            if (cue >= LiShuwenShadowF.CueHitBase)
            {
                int victimId = (cue - LiShuwenShadowF.CueHitBase) & 63;
                Entry victim = (uint)victimId < (uint)entries.Count ? entries[victimId] : null;
                if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                {
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, victimId, victim, 1.15f, 0.90f);
                    PlaySound(victim, "LiShuwen/K-UW-FHit2", 0.95f);
                }
                if (own) FollowCamera.Shake(5.5f, 0.14f);
                else if (victimId == boundUnitId) FollowCamera.Shake(7.0f, 0.18f);
                return;
            }

            bool posVisible = own || viewer == null || drawnWorld == null || drawnWorld.HasTeamSight(ev.Position, viewer.Team);
            if (!posVisible) return;

            var worldPos = WorldScale.ToWorld(ev.Position);
            if (cue == LiShuwenShadowF.CueLaunch)
            {
                PlaySound(e, "LiShuwen/K-UW-DHB", 0.85f);
                var dust = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 0.45f, worldPos, Quaternion.identity);
                if (dust != null)
                {
                    dust.Scale = 0.65f;
                    dust.SetTint(new Color(0.88f, 0.86f, 0.84f, 0.80f));
                }
            }
            else if (cue == LiShuwenShadowF.CueDissolve)
            {
                var puff = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 0.40f, worldPos, Quaternion.identity);
                if (puff != null)
                {
                    puff.Scale = 0.55f;
                    puff.SetTint(new Color(0.86f, 0.84f, 0.82f, 0.72f));
                }
            }
        }
    }
}
