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

        // Neutralizes zk_ms_lj_h.mdx's baked sand-brown geoset/emitter tint (0.49, 0.33, 0.22) into an airy
        // silver-white / pale wind-cyan cyclone funnel instead of an opaque brown dust cloud.
        static readonly Color LiShuwenFTornadoFunnelTint = new Color(1.52f, 2.55f, 4.75f, 0.62f);
        static readonly Color LiShuwenFTornadoWindTint = new Color(0.88f, 0.96f, 1.08f, 0.78f);
        static readonly Color LiShuwenFTornadoCoreTint = new Color(0.86f, 0.95f, 1.08f, 0.52f);
        static readonly Color LiShuwenFTornadoGroundWindTint = new Color(0.86f, 0.94f, 1.05f, 0.68f);
        static readonly Color LiShuwenFTornadoHitSparkTint = new Color(0.92f, 0.98f, 1.08f, 1.0f);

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

        void SpawnLiShuwenFTornado(Entry casterEntry, Unit caster, LiShuwenF f, bool casterHidden)
        {
            var dir2 = f.TornadoDir.LengthSquared() > 1e-6f ? f.TornadoDir : Simulation.SafeForward(caster);
            var dir3 = new Vector3(dir2.X, 0f, dir2.Y).normalized;
            var originGround = WorldScale.ToWorld(f.TornadoOrigin);
            var funnelPos = originGround + Vector3.up * 1.38f;
            var rot = WorldScale.ToRotation(dir2, Quaternion.identity);

            // Primary swirling cyclone funnel (Scale 0.92 * Wc3UnitScale 0.65 = 0.598: mouth ~1.62m -> far end ~5.88m, length ~1009u).
            var fx = SpawnTimed(AbilityVisual.LiShuwenFTornadoEffect, caster, -1, null, f.TornadoDuration, funnelPos, rot);
            if (fx != null)
            {
                fx.Scale = 0.92f;
                fx.SetTint(LiShuwenFTornadoFunnelTint);
                fx.SetSequence(0);
            }

            // Nozzle pressure wave anchoring the tornado eruption to Li Shuwen's palm.
            var mouthGround = originGround + dir3 * 0.35f;
            mouthGround.y = WorldScale.GroundY(mouthGround.x, mouthGround.z);
            var wave = SpawnTimed(AbilityVisual.LiShuwenTBlastWaveEffect, caster, -1, null, 0.95f, mouthGround, rot);
            if (wave != null)
            {
                wave.Scale = 1.28f;
                wave.SetTint(LiShuwenFTornadoWindTint);
                wave.SetSequence(0);
            }

            // Crisp translucent wind-core concentric vortex rings at the funnel throat.
            var core = SpawnTimed(AbilityVisual.LiShuwenTBlastConeEffect, caster, -1, null, 0.85f, funnelPos + dir3 * 0.25f, rot);
            if (core != null)
            {
                core.Scale = 1.05f;
                core.SetTint(LiShuwenFTornadoCoreTint);
                core.SetSequence(0);
            }

            // Sweeping ground wind drafts scouring along the tornado path.
            var windNearPos = originGround + dir3 * 1.45f;
            windNearPos.y = WorldScale.GroundY(windNearPos.x, windNearPos.z);
            var windNear = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, caster, -1, null, f.TornadoDuration + 0.15f, windNearPos, rot);
            if (windNear != null)
            {
                windNear.Scale = 1.25f;
                windNear.SetTint(LiShuwenFTornadoGroundWindTint);
                windNear.SetSequence(0);
            }

            var windFarPos = originGround + dir3 * 4.70f;
            windFarPos.y = WorldScale.GroundY(windFarPos.x, windFarPos.z);
            var windFar = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, caster, -1, null, f.TornadoDuration + 0.20f, windFarPos, rot);
            if (windFar != null)
            {
                windFar.Scale = 1.65f;
                windFar.SetTint(LiShuwenFTornadoGroundWindTint);
                windFar.SetSequence(0);
            }

            if (!casterHidden && casterEntry != null)
                PlaySound(casterEntry, LiShuwenFProcSound, 0.78f);
            else
                PlayPositionalSound(LiShuwenFProcSound, funnelPos, caster.TimeScale, caster.Id);
        }

        void HandleLiShuwenFCue(Unit caster, in SimEvent ev)
        {
            short cue = (short)ev.SecondaryId;
            if (cue < LiShuwenF.CueTornadoHitBase) return;
            int rel = cue - LiShuwenF.CueTornadoHitBase;
            int tickIndex = (rel >> 6) & 63;
            int victimId = rel & 63;
            Entry victim = (uint)victimId < (uint)entries.Count ? entries[victimId] : null;
            if (victim == null || victim.HiddenByFog || victim.Transform == null || !victim.Transform.gameObject.activeSelf) return;

            var jitter = new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(-0.14f, 0.20f), Random.Range(-0.22f, 0.22f));
            var pos = HitPos(victim) + jitter;
            var rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var fx = SpawnTimed(AbilityVisual.LiShuwenEHitEnemyEffect, caster, victimId, null, 0.42f, pos, rot);
            if (fx != null)
            {
                fx.Scale = 0.55f;
                fx.SetTint(LiShuwenFTornadoHitSparkTint);
                fx.SetSequence(0);
            }

            string hitSfx = (tickIndex & 1) == 0 ? "LiShuwen/K-UW-FHit2" : "LiShuwen/K-UW-FHit3";
            PlaySound(victim, hitSfx, 0.55f);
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
                    PlaySound(e, LiShuwenFVoiceSound);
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
                if (IsLiShuwenFTornadoVisible(f, unit, hidden)) SpawnLiShuwenFTornado(e, unit, f, hidden);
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
