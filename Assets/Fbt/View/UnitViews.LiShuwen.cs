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
            public int SeenQRecastTeleportSeq;
            public int SeenQRecastHitSeq;
            public int SeenStrikeSeq;
            public int SeenHitSeq;
            public int SeenFStanceSeq;
            public int SeenFProcSeq;
            public int SeenFStrikeSeq;
            public int SeenFBurstSeq;
            public int SeenFTornadoSeq;
            public int LastTargetId = -1;
            public int LastFTargetId = -1;
            public int LastStrikeIndex;
            public float StrikeFollowRate = 0.45f;
            public float QRecastAfterimageAccum = -1f;
            public Vector3 QRecastLastPos;
            public Quaternion QRecastLastRot;
            public float QRecastClipTime;
            public bool HasQRecastPose;
            public Vector3 LastPos;
            public Quaternion LastRot;
            public float CastClipTime;
            public bool HasCastPose;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                var eAb = LiShuwenE.Of(unit);
                SeenEHitSeq = eAb?.HitSeq ?? 0;
                SeenEWallHitSeq = eAb?.WallHitSeq ?? 0;
                var q2 = LiShuwenQRecast.Of(unit);
                SeenQRecastTeleportSeq = q2?.TeleportSeq ?? 0;
                SeenQRecastHitSeq = q2?.HitSeq ?? 0;
                QRecastAfterimageAccum = -1f;
                HasQRecastPose = false;
                var r = LiShuwenR.Of(unit);
                SeenStrikeSeq = r?.StrikeSeq ?? 0;
                SeenHitSeq = r?.HitSeq ?? 0;
                LastTargetId = r != null && r.TargetId >= 0 ? r.TargetId : -1;
                LastStrikeIndex = r != null && r.Active ? r.StrikeIndex : 0;
                var f = LiShuwenF.Of(unit);
                SeenFStanceSeq = f?.StanceSeq ?? 0;
                SeenFProcSeq = f?.ProcSeq ?? 0;
                SeenFStrikeSeq = f?.StrikeSeq ?? 0;
                SeenFBurstSeq = f?.BurstSeq ?? 0;
                SeenFTornadoSeq = f?.TornadoSeq ?? 0;
                LastFTargetId = f != null && f.TargetId >= 0 ? f.TargetId : -1;
                HasCastPose = false;
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed) { }
        }

        const float LiShuwenEKnockbackTrailInterval = 0.03f;
        const float LiShuwenQRecastAfterimageInterval = 0.03f;
        internal const string LiShuwenQRecastStrikeClip = "cc";
        internal const string LiShuwenQRecastHitSound = "LiShuwen/K-UW-FHit";
        // Matches WC3 K-BW D (Trig_K_UW_DActions Ghost_Pak: RGB 255/255/255, alpha 100/255, no glow).
        internal static readonly Color LiShuwenQRecastAfterimageTint = Color.white;
        internal static readonly Color LiShuwenQRecastAfterimageGlow = Color.clear;
        internal const string LiShuwenEHitSound = "LiShuwen/K-UW-HitDuang";
        internal const string LiShuwenFProcSound = "LiShuwen/K-UW-DHB";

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
            PlaySound(casterEntry, LiShuwenEHitSound);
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

        const float LiShuwenRHitstopSeconds = 0.06f;

        // Hit SFX cadence ported from K-BW F-F (no T buff, K_UW_F2_Duang); finisher uses the same heavy punch SFX.
        internal static readonly string[] LiShuwenRHitSounds =
        {
            "LiShuwen/K-UW-FHit",
            "Items/Strashilka/K-UW-F2Hit",
            "LiShuwen/K-UW-FHit3",
            "LiShuwen/K-UW-FHit2",
            "LiShuwen/K-UW-FHit2",
            "LiShuwen/K-UW-FHit",
        };

        internal static string ResolveLiShuwenRHitSound(int strikeIndex) =>
            LiShuwenRHitSounds[Mathf.Clamp(strikeIndex, 0, LiShuwenRHitSounds.Length - 1)];

        internal const string LiShuwenRTeleportSound = "YY-EXG";
        internal static readonly Color LiShuwenAfterimageTint = new Color(1.08f, 1.14f, 1.26f, 1f);
        internal static readonly Color LiShuwenAfterimageGlow = new Color(0.80f, 0.90f, 1.15f, 0.45f);
        internal static readonly Color LiShuwenFinisherAfterimageGlow = new Color(0.95f, 1.05f, 1.35f, 0.65f);

        // Adapted from WC3 Iori F / Nanaya F 15+: cool-white rim-lit frozen impact-pose silhouettes fading smoothly.
        internal static (float startAlpha, float fadeDelay, float fadeDuration, float backOffset, float sideOffset)
            ResolveLiShuwenRAfterimage(int strikeIndex, bool volleyFinisher)
        {
            float side = ((strikeIndex & 1) == 0 ? -1f : 1f) * 0.06f;
            return volleyFinisher
                ? (0.66f, 0.18f, 0.50f, 0.14f, side)
                : (0.56f, 0.14f, 0.40f, 0.14f, side);
        }

        void SpawnLiShuwenRStrikeAfterimage(Entry e, int entryIndex, Unit unit, LiShuwenR r, int strikeIndex, bool volleyFinisher)
        {
            if (e.Transform == null) return;
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            var (clip, startTime, windupRate, _) = ResolveLiShuwenRStrikeClip(r.CurrentAnimIndex, r.StrikeWindup);
            float impactTime = startTime + r.StrikeWindup * windupRate;
            var (startAlpha, fadeDelay, fadeDuration, backOffset, sideOffset) = ResolveLiShuwenRAfterimage(strikeIndex, volleyFinisher);
            var pos = e.Transform.position - e.Transform.forward * backOffset + e.Transform.right * sideOffset;
            SpawnIkkiAfterimage(prefab, pos, e.Transform.rotation, clip, impactTime, entryIndex, unit.TimeScale,
                animRate: 0f, freezeDuration: 0f, startAlpha: startAlpha, fadeDelay: fadeDelay, fadeDuration: fadeDuration,
                tint: LiShuwenAfterimageTint, glow: volleyFinisher ? LiShuwenFinisherAfterimageGlow : LiShuwenAfterimageGlow);
        }

        void SpawnLiShuwenTeleportEffect(Entry e, Unit unit)
        {
            if (e.Transform == null) return;
            PlaySound(e, LiShuwenRTeleportSound);
        }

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
            var dir3 = new Vector3(dir2.X, 0f, dir2.Y).normalized;
            // zk_ms_lj_h.mdx cone mouth sits at local X~0 and extends forward to +1687: spawn directly at Li Shuwen's fist.
            var pos = WorldScale.ToWorld(f.TornadoOrigin);
            pos.y = WorldScale.GroundY(pos.x, pos.z) + 1.25f;
            var fx = SpawnTimed(AbilityVisual.LiShuwenFTornadoEffect, caster, -1, null, f.TornadoDuration, pos, Quaternion.LookRotation(dir3));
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

        // 5 distinct strike clips, each starting at coiled windup and scaling windupRate
        // to r.StrikeWindup so impact lands on the exact frame regardless of KV strike_windup tuning.
        internal static (string clip, float startTime, float windupRate, float followRate) ResolveLiShuwenRStrikeClip(int animIndex, float windupSeconds = 0.12f)
        {
            var (clip, start, impact, follow) = animIndex switch
            {
                0 => ("attack_1", 0.06f, 0.20f, 0.45f), // 0.20s = full straight punch extension
                1 => ("attack_2", 0.72f, 1.01f, 0.45f), // 1.01s = full overhead slam impact
                2 => ("attack_3", 0.20f, 0.36f, 0.45f), // 0.36s = full forward strike extension (rHand.z = 1.02)
                3 => ("zp",       0.28f, 0.43f, 0.45f), // 0.43s = explosive extended palm thrust
                _ => ("zp2",      0.22f, 0.37f, 0.45f), // 0.37s = deep-stance twisting strike impact
            };
            float rate = windupSeconds > 1e-4f ? (impact - start) / windupSeconds : 1.5f;
            return (clip, start, rate, follow);
        }

        static bool IsLiShuwenRPaired(LiShuwenR ownLiR, Unit ownUnit, Unit predicted) =>
            (ownLiR != null && ownLiR.Active && ownLiR.TargetId == predicted.Id)
            || (LiShuwenR.Of(predicted) is LiShuwenR casterLiR && casterLiR.Active && casterLiR.TargetId == ownUnit.Id)
            || (LiShuwenF.Of(ownUnit) is LiShuwenF ownLiF && ownLiF.Stage >= LiShuwenFStage.Windup && ownLiF.TargetId == predicted.Id)
            || (LiShuwenF.Of(predicted) is LiShuwenF casterLiF && casterLiF.Stage >= LiShuwenFStage.Windup && casterLiF.TargetId == ownUnit.Id);

        bool ShowLiShuwen(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool usePredicted, bool hidden, bool own)
        {
            var q2 = LiShuwenQRecast.Of(unit);
            var eAb = LiShuwenE.Of(unit);
            var r = LiShuwenR.Of(unit);
            var f = LiShuwenF.Of(unit);
            if (q2 == null && eAb == null && r == null && f == null) return false;

            if (!(e.LoadoutView is LiShuwenLoadoutView lv))
            {
                lv = new LiShuwenLoadoutView();
                e.LoadoutView = lv;
            }

            if (q2 != null)
            {
                bool inBackdash = unit.IsAlive && !hidden && e.Transform != null
                    && unit.Dash is DashState qDash && qDash.AbilityIndex >= 0 && qDash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[qDash.AbilityIndex] is LiShuwenQRecast;
                if (inBackdash)
                {
                    float clipTime = e.Animation != null && e.Animation["zj"] is AnimationState zs ? zs.time : 0.12f;
                    lv.QRecastLastPos = e.Transform.position;
                    lv.QRecastLastRot = e.Transform.rotation;
                    lv.QRecastClipTime = clipTime;
                    lv.HasQRecastPose = true;

                    bool spawnNow = lv.QRecastAfterimageAccum < 0f;
                    if (spawnNow) lv.QRecastAfterimageAccum = 0f;
                    else lv.QRecastAfterimageAccum += frameDt * unit.TimeScale;
                    if (spawnNow || lv.QRecastAfterimageAccum >= LiShuwenQRecastAfterimageInterval)
                    {
                        lv.QRecastAfterimageAccum %= LiShuwenQRecastAfterimageInterval;
                        var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                        SpawnIkkiAfterimage(prefab, e.Transform.position, e.Transform.rotation, "zj", clipTime, entryIndex, unit.TimeScale,
                            animRate: 0f, freezeDuration: 0f, startAlpha: 0.44f, fadeDelay: 0.16f, fadeDuration: 0.18f,
                            tint: LiShuwenQRecastAfterimageTint, glow: LiShuwenQRecastAfterimageGlow);
                    }
                }
                else
                {
                    lv.QRecastAfterimageAccum = -1f;
                }

                if (q2.TeleportSeq == 0 || (!usePredicted && q2.TeleportSeq < lv.SeenQRecastTeleportSeq))
                    lv.SeenQRecastTeleportSeq = q2.TeleportSeq;
                if (q2.TeleportSeq > lv.SeenQRecastTeleportSeq)
                {
                    lv.SeenQRecastTeleportSeq = q2.TeleportSeq;
                    if (lv.HasQRecastPose && unit.IsAlive && !hidden)
                    {
                        var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                        SpawnIkkiAfterimage(prefab, lv.QRecastLastPos, lv.QRecastLastRot, "zj", lv.QRecastClipTime, entryIndex, unit.TimeScale,
                            animRate: 0f, freezeDuration: 0f, startAlpha: 0.48f, fadeDelay: 0.18f, fadeDuration: 0.20f,
                            tint: LiShuwenQRecastAfterimageTint, glow: LiShuwenQRecastAfterimageGlow);
                    }
                    lv.HasQRecastPose = false;
                    if (e.Transform != null && unit.Facing.LengthSquared() > 1e-6f)
                        e.Transform.rotation = Quaternion.LookRotation(new Vector3(unit.Facing.X, 0f, unit.Facing.Y));
                    if (unit.IsAlive && !hidden && e.Animation != null && e.Animation[LiShuwenQRecastStrikeClip] is AnimationState strikeSt)
                    {
                        const float strikeRate = 2.60f;
                        strikeSt.speed = strikeRate * unit.TimeScale;
                        strikeSt.time = 0.24f;
                        e.Bodygroups?.ApplyAt(strikeSt.clip, 0.24f);
                        e.Animation.Play(LiShuwenQRecastStrikeClip);
                        e.Animation.Sample();
                        e.Clip = LiShuwenQRecastStrikeClip;
                        e.ActionBaseRate = strikeRate;
                        e.ActionRemaining = 0.16f;
                        e.PlayOutRate = 1.60f;
                    }
                }
                else if (!inBackdash)
                {
                    lv.HasQRecastPose = false;
                }

                if (q2.HitSeq == 0 || (!usePredicted && q2.HitSeq < lv.SeenQRecastHitSeq))
                    lv.SeenQRecastHitSeq = q2.HitSeq;
                if (q2.HitSeq > lv.SeenQRecastHitSeq)
                {
                    lv.SeenQRecastHitSeq = q2.HitSeq;
                    if (!hidden)
                    {
                        int hitId = q2.LastHitTargetId;
                        Entry targetEntry = hitId >= 0 && hitId < entries.Count ? entries[hitId] : null;
                        if (targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf)
                            SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, hitId, targetEntry, 1.20f);
                        PlaySound(e, LiShuwenQRecastHitSound);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(10.0f, 0.30f);
                }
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

            bool acting = false;
            if (r != null)
            {
                if (unit.Casting == r)
                {
                    if (!hidden && e.Transform != null)
                    {
                        lv.LastPos = e.Transform.position;
                        lv.LastRot = e.Transform.rotation;
                        lv.CastClipTime = e.Animation != null && e.Animation["wuerda"] is AnimationState ws ? ws.time : 0.70f;
                        lv.HasCastPose = true;
                    }
                    else
                    {
                        lv.HasCastPose = false;
                    }
                }

                bool strikeAdvanced = false;
                if (r.StrikeSeq == 0 || (!usePredicted && r.StrikeSeq < lv.SeenStrikeSeq))
                    lv.SeenStrikeSeq = r.StrikeSeq;
                if (r.StrikeSeq > lv.SeenStrikeSeq)
                {
                    lv.SeenStrikeSeq = r.StrikeSeq;
                    strikeAdvanced = true;
                    bool teleportStrike = r.StrikeIndex == 0 || r.StrikeIndex == r.StrikesPerPhase;
                    if (r.StrikeIndex == 0 && lv.HasCastPose)
                    {
                        lv.HasCastPose = false;
                        if (unit.IsAlive && !hidden)
                        {
                            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                            SpawnIkkiAfterimage(prefab, lv.LastPos, lv.LastRot, "wuerda", lv.CastClipTime, entryIndex, unit.TimeScale,
                                animRate: 0f, freezeDuration: 0f, startAlpha: 0.56f, fadeDelay: 0.06f, fadeDuration: 0.42f,
                                tint: LiShuwenAfterimageTint, glow: LiShuwenAfterimageGlow);
                        }
                    }
                    if (teleportStrike && unit.IsAlive && !hidden)
                        SpawnLiShuwenTeleportEffect(e, unit);
                    if (unit.IsAlive && !hidden && e.Animation != null)
                    {
                        var (clip, startTime, windupRate, followRate) = ResolveLiShuwenRStrikeClip(r.CurrentAnimIndex, r.StrikeWindup);
                        if (e.Animation[clip] is AnimationState state)
                        {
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
                if (r.Active) lv.LastStrikeIndex = r.StrikeIndex;
                else if (strikeAdvanced && lv.LastStrikeIndex + 1 < r.StrikesPerPhase * 2) lv.LastStrikeIndex++;

                if (r.HitSeq == 0 || (!usePredicted && r.HitSeq < lv.SeenHitSeq))
                    lv.SeenHitSeq = r.HitSeq;
                if (r.HitSeq > lv.SeenHitSeq)
                {
                    lv.SeenHitSeq = r.HitSeq;
                    int hitStrikeIndex = r.Active ? r.StrikeIndex : lv.LastStrikeIndex;
                    bool volleyFinisher = !r.Active || (r.StrikesPerPhase > 0 && (hitStrikeIndex + 1) % r.StrikesPerPhase == 0);
                    if (!hidden)
                    {
                        int targetId = r.TargetId >= 0 ? r.TargetId : lv.LastTargetId;
                        Entry targetEntry = targetId >= 0 && targetId < entries.Count ? entries[targetId] : null;
                        if (targetEntry != null && !targetEntry.HiddenByFog && targetEntry.Transform != null && targetEntry.Transform.gameObject.activeSelf)
                            SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, unit, targetId, targetEntry, 1.20f);
                        PlaySound(e, ResolveLiShuwenRHitSound(hitStrikeIndex));
                        SpawnLiShuwenRStrikeAfterimage(e, entryIndex, unit, r, hitStrikeIndex, volleyFinisher);
                    }
                    if (own && !hidden)
                        FollowCamera.Shake(volleyFinisher ? 9.0f : 5.0f, volleyFinisher ? 0.18f : 0.10f);
                }

                if (!r.Active && unit.Casting != r) lv.HasCastPose = false;

                if (r.Active && unit.IsAlive)
                {
                    if (e.Animation != null && e.Clip != null && e.Animation[e.Clip] is AnimationState st)
                    {
                        float rate = r.WaitingHit ? e.ActionBaseRate
                            : (r.Timer > r.StrikeInterval - LiShuwenRHitstopSeconds ? 0f : lv.StrikeFollowRate);
                        st.speed = rate * unit.TimeScale;
                    }
                    acting = true;
                }
            }

            if (f != null) acting |= ShowLiShuwenF(e, lv, unit, f, usePredicted, hidden, own);
            return acting;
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
                if (!hidden) PlaySound(e, "LiShuwen/K-UW-FHit");
                else if (victimVisible) PlaySound(targetEntry, "LiShuwen/K-UW-FHit");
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
