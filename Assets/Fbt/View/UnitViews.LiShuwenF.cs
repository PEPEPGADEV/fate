using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // cqq clip (fbx frames 1130..1240, 30 fps, 3.667s):
        //   0.00..1.05s = arm lowers and snaps forward to exact fist thrust peak (rHand.z = 0.51, rFore.z = 0.19)
        //   1.05..2.52s = hand retracts, head lowers (headUpY 0.18->0.54) and coat billows at 2.52s -> delayed QQQQQ + tornado release
        internal const float LiShuwenFCqqStrikeTime = 1.05f;
        internal const float LiShuwenFCqqCoatFlareTime = 2.52f;
        const float LiShuwenFSpClipLength = 1.80f;

        internal static (float strikeRate, float holdRate) ResolveLiShuwenFCqqRates(float strikeDelay, float burstDelay)
        {
            float strikeRate = strikeDelay > 1e-4f ? LiShuwenFCqqStrikeTime / strikeDelay : 2.80f;
            float holdRate = burstDelay > 1e-4f ? (LiShuwenFCqqCoatFlareTime - LiShuwenFCqqStrikeTime) / burstDelay : 2.80f;
            return (strikeRate, holdRate);
        }

        bool IsLiShuwenFTornadoVisible(LiShuwenF f, Unit unit, bool casterHidden)
        {
            if (!casterHidden) return true;
            var dir = f.TornadoDir.LengthSquared() > 1e-6f ? f.TornadoDir : Simulation.SafeForward(unit);
            return IsPointVisible(f.TornadoOrigin)
                || IsPointVisible(f.TornadoOrigin + dir * (f.TornadoLength * 0.5f))
                || IsPointVisible(f.TornadoOrigin + dir * f.TornadoLength);
        }

        void SpawnLiShuwenFTornado(Unit caster, LiShuwenF f)
        {
            var dir2 = f.TornadoDir.LengthSquared() > 1e-6f ? f.TornadoDir : Simulation.SafeForward(caster);
            // zk_ms_lj_h.mdx cone mouth sits at local X~0 and extends forward to +1687: spawn directly at Li Shuwen's fist.
            var pos = WorldScale.ToWorld(f.TornadoOrigin) + Vector3.up * 1.25f;
            var rot = WorldScale.ToRotation(dir2, Quaternion.identity);
            var fx = SpawnTimed(AbilityVisual.LiShuwenFTornadoEffect, caster, -1, null, f.TornadoDuration, pos, rot);
            if (fx != null) { fx.Scale = 0.78f; fx.SetSequence(0); }
        }

        void SpawnLiShuwenFEmote(Entry e, Unit unit)
        {
            if (e.Transform == null) return;
            var anchor = ResolveHeadBone(e.Transform, unit.Loadout) ?? e.Transform;
            var emote = SpawnTimed(AbilityVisual.LiShuwenFEmoteEffect, unit, unit.Id, anchor, 1.50f,
                anchor.position + Vector3.up * 0.55f, Quaternion.identity, positionOnly: true);
            if (emote != null)
            {
                emote.Scale = 1.15f;
                emote.AttachmentHeightOffset = 0.55f;
            }
        }

        bool ShowLiShuwenF(Entry e, LiShuwenLoadoutView lv, Unit unit, LiShuwenF f, bool usePredicted, bool hidden, bool own)
        {
            if (f.TargetId >= 0) lv.LastFTargetId = f.TargetId;
            var (strikeRate, holdRate) = ResolveLiShuwenFCqqRates(f.StrikeDelay, f.BurstDelay);
            float stanceRate = f.StanceDuration > 1e-4f ? LiShuwenFSpClipLength / f.StanceDuration : 1.80f;

            if (f.StanceSeq == 0 || (!usePredicted && f.StanceSeq < lv.SeenFStanceSeq))
                lv.SeenFStanceSeq = f.StanceSeq;
            if (f.StanceSeq > lv.SeenFStanceSeq)
            {
                lv.SeenFStanceSeq = f.StanceSeq;
                if (unit.IsAlive && !hidden && e.Animation != null && e.Animation["sp"] is AnimationState st)
                {
                    st.speed = stanceRate * unit.TimeScale;
                    st.time = 0f;
                    e.Bodygroups?.ApplyAt(st.clip, 0f);
                    e.Animation.CrossFade("sp", ViewClock.ScaledCrossFade(0.06f, unit.TimeScale));
                    e.Clip = "sp";
                    e.ActionBaseRate = stanceRate;
                    e.ActionRemaining = f.StanceDuration;
                    e.PlayOutRate = -1f;
                }
            }

            if (f.ProcSeq == 0 || (!usePredicted && f.ProcSeq < lv.SeenFProcSeq))
                lv.SeenFProcSeq = f.ProcSeq;
            if (f.ProcSeq > lv.SeenFProcSeq)
            {
                lv.SeenFProcSeq = f.ProcSeq;
                if (unit.IsAlive && !hidden)
                {
                    PlaySound(e, LiShuwenFProcSound);
                    SpawnLiShuwenFEmote(e, unit);
                    if (e.Animation != null && e.Animation["cqq"] is AnimationState st)
                    {
                        st.speed = strikeRate * unit.TimeScale;
                        st.time = 0f;
                        e.Bodygroups?.ApplyAt(st.clip, 0f);
                        e.Animation.Play("cqq");
                        e.Animation.Sample();
                        e.Clip = "cqq";
                        e.ActionBaseRate = strikeRate;
                        e.ActionRemaining = f.StrikeDelay + f.BurstDelay + 0.65f;
                        e.PlayOutRate = 1.4f;
                    }
                }
            }

            if (f.StrikeSeq == 0 || (!usePredicted && f.StrikeSeq < lv.SeenFStrikeSeq))
                lv.SeenFStrikeSeq = f.StrikeSeq;
            if (f.StrikeSeq > lv.SeenFStrikeSeq)
            {
                lv.SeenFStrikeSeq = f.StrikeSeq;
                if (!hidden) PlaySound(e, "LiShuwen/K-UW-FHit2");
                if (own && !hidden) FollowCamera.Shake(5.5f, 0.12f);
            }

            if (f.BurstSeq == 0 || (!usePredicted && f.BurstSeq < lv.SeenFBurstSeq))
                lv.SeenFBurstSeq = f.BurstSeq;
            if (f.BurstSeq > lv.SeenFBurstSeq)
            {
                lv.SeenFBurstSeq = f.BurstSeq;
                int targetId = f.TargetId >= 0 ? f.TargetId : lv.LastFTargetId;
                Entry targetEntry = targetId >= 0 && targetId < entries.Count ? entries[targetId] : null;
                bool victimVisible = targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf;
                if (victimVisible)
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, targetId, targetEntry, 1.25f);
                if (!hidden) PlaySound(e, LiShuwenFHitSound);
                else if (victimVisible) PlaySound(targetEntry, LiShuwenFHitSound);
                if (own && !hidden) FollowCamera.Shake(10.0f, 0.22f);
            }

            if (f.TornadoSeq == 0 || (!usePredicted && f.TornadoSeq < lv.SeenFTornadoSeq))
                lv.SeenFTornadoSeq = f.TornadoSeq;
            if (f.TornadoSeq > lv.SeenFTornadoSeq)
            {
                lv.SeenFTornadoSeq = f.TornadoSeq;
                if (IsLiShuwenFTornadoVisible(f, unit, hidden)) SpawnLiShuwenFTornado(unit, f);
            }

            if (f.Active && unit.IsAlive)
            {
                if (e.Animation != null && e.Clip != null && e.Animation[e.Clip] is AnimationState st)
                {
                    float rate = f.Stage == LiShuwenFStage.Stance ? stanceRate
                        : f.Stage == LiShuwenFStage.Windup ? strikeRate : holdRate;
                    st.speed = rate * unit.TimeScale;
                }
                return true;
            }
            return false;
        }
    }
}
