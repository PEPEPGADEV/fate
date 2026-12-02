using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenLoadoutView : IUnitLoadoutView
        {
            public int SeenEHitSeq;
            public int SeenEWallHitSeq;
            public int SeenStrikeSeq;
            public int SeenHitSeq;
            public int LastTargetId = -1;
            public float StrikeFollowRate = 0.45f;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                var eAb = LiShuwenE.Of(unit);
                SeenEHitSeq = eAb?.HitSeq ?? 0;
                SeenEWallHitSeq = eAb?.WallHitSeq ?? 0;
                var r = LiShuwenR.Of(unit);
                SeenStrikeSeq = r?.StrikeSeq ?? 0;
                SeenHitSeq = r?.HitSeq ?? 0;
                LastTargetId = r != null && r.TargetId >= 0 ? r.TargetId : -1;
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed) { }
        }

        const float LiShuwenHitDuration = 0.40f;
        const float LiShuwenEKnockbackTrailInterval = 0.03f;

        void ShowLiShuwenEExecute(Entry e, Unit unit)
        {
            if (e.Transform == null) return;
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
            var pos = e.Transform.position;

            var dust = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 1.55f, pos, rot);
            if (dust != null) { dust.Scale = 1.10f; dust.SetSequence(0); }

            var burst = SpawnTimed(AbilityVisual.LiShuwenEDashBurstEffect, unit, -1, null, 0.50f, pos, rot);
            if (burst != null) { burst.Scale = 1.10f; burst.SetSequence(0); }
        }

        void SpawnLiShuwenEHit(Entry casterEntry, Unit caster, int targetId)
        {
            if (casterEntry.Transform == null) return;
            float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
            var facing = new Vector3(caster.Facing.X, 0f, caster.Facing.Y);
            var dir = facing.sqrMagnitude > 1e-6f ? facing.normalized : casterEntry.Transform.forward;
            var backRot = Quaternion.LookRotation(-dir);

            var ahead = casterEntry.Transform.position + dir * (50f * wc3Meters);
            ahead.y = WorldScale.GroundY(ahead.x, ahead.z);

            var nituPos = ahead + dir * (30f * WorldScale.MetersPerUnit);
            nituPos.y = WorldScale.GroundY(nituPos.x, nituPos.z);

            // nitu.mdx extends along -X in model space, so backRot aims the ground wave forward along the knockback.
            var nitu = SpawnTimed(AbilityVisual.LiShuwenEHitNituEffect, caster, -1, null, 1.50f, nituPos, backRot);
            if (nitu != null) { nitu.Scale = 1.45f; nitu.SetSequence(0); }

            var stomp = SpawnTimed(AbilityVisual.LiShuwenEHitStompEffect, caster, -1, null, 2.55f, ahead, backRot);
            if (stomp != null) { stomp.Scale = 1.55f; stomp.SetSequence(0); }

            if ((uint)targetId < (uint)entries.Count)
            {
                var victim = entries[targetId];
                if (!victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                    SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, caster, targetId, victim, 1.20f);
            }
        }

        void SpawnLiShuwenEWallHit(Simulation drawnWorld, Unit caster, int targetId)
        {
            if ((uint)targetId >= (uint)entries.Count) return;
            var victim = entries[targetId];
            if (victim.HiddenByFog || victim.Transform == null || !victim.Transform.gameObject.activeSelf) return;

            var victimUnit = drawnWorld?.GetUnit(targetId);
            var pos = victimUnit != null ? WorldScale.ToWorld(victimUnit.Position) : victim.Transform.position;
            pos.y = WorldScale.GroundY(pos.x, pos.z);
            var rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, caster, targetId, victim, 1.20f);

           // var ring = SpawnTimed(AbilityVisual.LiShuwenEWallRingEffect, caster, -1, null, 0.8f, pos, rot);
           // if (ring != null) { ring.Scale = 0.65f; ring.SetSequence(0); }

            var stomp = SpawnTimed(AbilityVisual.LiShuwenEWallStompEffect, caster, -1, null, 1.50f, pos, rot);
            if (stomp != null) { stomp.Scale = 0.80f; stomp.SetSequence(0); }
        }

        void UpdateLiShuwenEKnockbackTrail(Entry e, Simulation drawnWorld, Unit unit, bool hidden, bool worldPaused)
        {
            bool active = false;
            Unit owner = null;
            if (!hidden && !e.MeshHidden && unit.IsAlive && e.Transform != null
                && unit.Knockback is KnockbackState kb && kb.SourceAbilityIndex >= 0)
            {
                owner = drawnWorld.GetUnit(kb.ClockOwnerId);
                active = owner != null && kb.SourceAbilityIndex < owner.Abilities.Count
                    && owner.Abilities[kb.SourceAbilityIndex] is LiShuwenE;
            }
            if (!active)
            {
                e.KnockbackTrailTimer = -1f;
                return;
            }
            if (worldPaused) return;

            float dt = frameDt * owner.TimeScale;
            if (e.KnockbackTrailTimer < 0f)
            {
                e.KnockbackTrailTimer = LiShuwenEKnockbackTrailInterval;
                SpawnLiShuwenEKnockbackPuff(e, owner);
                return;
            }
            e.KnockbackTrailTimer -= dt;
            int spawns = 0;
            while (e.KnockbackTrailTimer <= 0f && spawns < 3)
            {
                e.KnockbackTrailTimer += LiShuwenEKnockbackTrailInterval;
                SpawnLiShuwenEKnockbackPuff(e, owner);
                spawns++;
            }
        }

        void SpawnLiShuwenEKnockbackPuff(Entry victim, Unit owner)
        {
            var pos = victim.Transform.position;
            pos.y = WorldScale.GroundY(pos.x, pos.z);
            var fx = SpawnTimed(AbilityVisual.LiShuwenEKnockbackTrailEffect, owner, -1, null, 2.10f, pos,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (fx != null) fx.Stop();
        }

        void SpawnLiShuwenHit(Unit caster, Entry targetEntry, int targetId, float scale, float speedMult)
        {
            const float fallbackHeight = 1.15f;
            const float cameraBias = 0.65f;
            var attach = targetEntry?.HitLocation != null ? targetEntry.HitLocation : targetEntry?.Transform;
            float heightOffset = targetEntry?.HitLocation != null ? 0f : fallbackHeight;
            var at = attach != null ? attach.position + Vector3.up * heightOffset : Vector3.zero;
            float rate = Mathf.Max(1f, speedMult);
            var fx = SpawnTimed(AbilityVisual.LiShuwenHitEffect, caster, targetId, attach, LiShuwenHitDuration / rate + 0.1f, at, Quaternion.identity, positionOnly: attach != null);
            if (fx != null)
            {
                fx.Scale = scale;
                if (attach != null)
                {
                    fx.AttachmentHeightOffset = heightOffset;
                    fx.AttachmentCameraOffset = cameraBias;
                }
                fx.BindClock(caster.Id, rate);
                if (timedEffects.Count > 0 && timedEffects[timedEffects.Count - 1].Effect == fx)
                    timedEffects[timedEffects.Count - 1].BaseClockMultiplier = rate;
            }
        }

        const float LiShuwenRHitstopSeconds = 0.06f;

        // 5 distinct strike clips (attack_3 moved to W), each starting at coiled windup and scaling windupRate
        // to r.StrikeWindup so impact lands on the exact frame regardless of KV strike_windup tuning.
        internal static (string clip, float startTime, float windupRate, float followRate) ResolveLiShuwenRStrikeClip(int animIndex, float windupSeconds = 0.12f)
        {
            var (clip, start, impact, follow) = animIndex switch
            {
                0 => ("attack_1", 0.06f, 0.20f, 0.45f), // 0.20s = full straight punch extension
                1 => ("attack_2", 0.72f, 1.01f, 0.45f), // 1.01s = full overhead slam impact
                2 => ("cc",       0.21f, 0.36f, 0.45f), // 0.36s = full forward lunge strike
                3 => ("zp",       0.28f, 0.43f, 0.45f), // 0.43s = explosive extended palm thrust
                _ => ("zp2",      0.22f, 0.37f, 0.45f), // 0.37s = deep-stance twisting strike impact
            };
            float rate = windupSeconds > 1e-4f ? (impact - start) / windupSeconds : 1.5f;
            return (clip, start, rate, follow);
        }

        static bool IsLiShuwenRPaired(LiShuwenR ownLiR, Unit ownUnit, Unit predicted) =>
            (ownLiR != null && ownLiR.Active && ownLiR.TargetId == predicted.Id)
            || (LiShuwenR.Of(predicted) is LiShuwenR casterLiR && casterLiR.Active && casterLiR.TargetId == ownUnit.Id);

        bool ShowLiShuwen(Entry e, Simulation drawnWorld, Unit unit, bool usePredicted, bool hidden, bool own)
        {
            var eAb = LiShuwenE.Of(unit);
            var r = LiShuwenR.Of(unit);
            if (eAb == null && r == null) return false;

            if (!(e.LoadoutView is LiShuwenLoadoutView lv))
            {
                lv = new LiShuwenLoadoutView();
                e.LoadoutView = lv;
            }

            if (eAb != null)
            {
                if (eAb.HitSeq == 0 || (!usePredicted && eAb.HitSeq < lv.SeenEHitSeq))
                    lv.SeenEHitSeq = eAb.HitSeq;
                if (eAb.HitSeq > lv.SeenEHitSeq)
                {
                    lv.SeenEHitSeq = eAb.HitSeq;
                    if (!hidden) SpawnLiShuwenEHit(e, unit, eAb.HitTargetId);
                }

                if (eAb.WallHitSeq == 0 || (!usePredicted && eAb.WallHitSeq < lv.SeenEWallHitSeq))
                    lv.SeenEWallHitSeq = eAb.WallHitSeq;
                if (eAb.WallHitSeq > lv.SeenEWallHitSeq)
                {
                    lv.SeenEWallHitSeq = eAb.WallHitSeq;
                    SpawnLiShuwenEWallHit(drawnWorld, unit, eAb.WallHitTargetId);
                }
            }

            if (r == null) return false;

            if (r.StrikeSeq == 0 || (!usePredicted && r.StrikeSeq < lv.SeenStrikeSeq))
                lv.SeenStrikeSeq = r.StrikeSeq;
            if (r.StrikeSeq > lv.SeenStrikeSeq)
            {
                lv.SeenStrikeSeq = r.StrikeSeq;
                if (unit.IsAlive && !hidden && e.Animation != null)
                {
                    var (clip, startTime, windupRate, followRate) = ResolveLiShuwenRStrikeClip(r.CurrentAnimIndex, r.StrikeWindup);
                    if (e.Animation[clip] is AnimationState state)
                    {
                        bool teleportStrike = r.StrikeIndex == 0 || r.StrikeIndex == r.StrikesPerPhase;
                        state.speed = windupRate * unit.TimeScale;
                        state.time = startTime;
                        e.Bodygroups?.ApplyAt(state.clip, startTime);
                        if (teleportStrike)
                        {
                            e.Animation.Play(clip);
                            e.Animation.Sample();
                        }
                        else
                        {
                            e.Animation.CrossFade(clip, ViewClock.ScaledCrossFade(0.02f, unit.TimeScale));
                        }
                        e.Clip = clip;
                        e.ActionBaseRate = windupRate;
                        lv.StrikeFollowRate = followRate;
                        e.ActionRemaining = r.StrikeWindup + 0.16f;
                        e.PlayOutRate = 1.6f;
                    }
                }
            }

            if (r.TargetId >= 0) lv.LastTargetId = r.TargetId;

            if (r.HitSeq == 0 || (!usePredicted && r.HitSeq < lv.SeenHitSeq))
                lv.SeenHitSeq = r.HitSeq;
            if (r.HitSeq > lv.SeenHitSeq)
            {
                lv.SeenHitSeq = r.HitSeq;
                bool volleyFinisher = !r.Active || (r.StrikesPerPhase > 0 && (r.StrikeIndex + 1) % r.StrikesPerPhase == 0);
                if (!hidden)
                {
                    int targetId = r.TargetId >= 0 ? r.TargetId : lv.LastTargetId;
                    Entry targetEntry = targetId >= 0 && targetId < entries.Count ? entries[targetId] : null;
                    if (targetEntry != null)
                    {
                        float cadence = r.StrikeInterval + r.StrikeWindup;
                        float hitSpeed = cadence > 0.05f ? LiShuwenHitDuration / (cadence * 0.90f) : 1.5f;
                        SpawnLiShuwenHit(unit, targetEntry, targetId, volleyFinisher ? 3.2f : 2.5f, hitSpeed);
                    }
                }
                if (own && !hidden)
                    FollowCamera.Shake(volleyFinisher ? 9.0f : 5.0f, volleyFinisher ? 0.18f : 0.10f);
            }

            if (r.Active && unit.IsAlive)
            {
                if (e.Animation != null && e.Clip != null && e.Animation[e.Clip] is AnimationState st)
                {
                    float rate = r.WaitingHit ? e.ActionBaseRate
                        : (r.Timer > r.StrikeInterval - LiShuwenRHitstopSeconds ? 0f : lv.StrikeFollowRate);
                    st.speed = rate * unit.TimeScale;
                }
                return true;
            }
            return false;
        }
    }
}
