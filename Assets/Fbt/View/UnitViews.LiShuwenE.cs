using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenECloneRig
        {
            public GameObject Prefab;
            public GameObject Root;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public Renderer[] Renderers;
        }

        const string LiShuwenECloneClip = "tsk";
        const float LiShuwenECloneWindupRate = 1.65f;
        const float LiShuwenECloneDashStartTime = 0.33f;
        const float LiShuwenECloneDashRate = 2.60f;
        const float LiShuwenECloneMaxAlpha = 0.80f;
        const float LiShuwenECloneHoldSeconds = 0.08f;
        const float LiShuwenECloneFadeSeconds = 0.22f;
        const float LiShuwenECloneAfterimageSpacing = 1.25f;
        // Keep natural li_shuwen.fbx model colors (no blue ghost tint).
        static readonly Color LiShuwenECloneTint = Color.white;
        static readonly Color LiShuwenECloneGlow = Color.clear;

        void ShowLiShuwenEExecuteAt(Unit unit, Vector3 pos, Quaternion rot, float scaleMult = 1f)
        {
            var dust = SpawnTimed(AbilityVisual.LiShuwenEDashDustEffect, unit, -1, null, 1.55f, pos, rot);
            if (dust != null) { dust.Scale = 1.10f * scaleMult; dust.SetSequence(0); }

            var burst = SpawnTimed(AbilityVisual.LiShuwenEDashBurstEffect, unit, -1, null, 0.50f, pos, rot);
            if (burst != null) { burst.Scale = 1.10f * scaleMult; burst.SetSequence(0); }
        }

        void ShowLiShuwenEExecute(Entry e, Unit unit, float scaleMult = 1f)
        {
            if (e.Transform == null) return;
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
            ShowLiShuwenEExecuteAt(unit, e.Transform.position, rot, scaleMult);
        }

        void SpawnLiShuwenEHitAt(Entry soundEntry, Unit caster, Vector3 originPos, Vector3 dir, int targetId, float scaleMult = 1f, bool nituOnly = false)
        {
            float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
            var normDir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            var backRot = Quaternion.LookRotation(-normDir);

            Entry victim = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            bool victimVisible = victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf;

            var stompPos = victimVisible ? victim.Transform.position : originPos + normDir * (50f * wc3Meters);
            stompPos.y = WorldScale.GroundY(stompPos.x, stompPos.z);

            var nituPos = victimVisible
                ? victim.Transform.position + normDir * (30f * wc3Meters)
                : originPos + normDir * (80f * wc3Meters);
            nituPos.y = WorldScale.GroundY(nituPos.x, nituPos.z);

            // nitu.mdx extends along -X in model space, so backRot aims the ground wave forward along the knockback.
            var nitu = SpawnTimed(AbilityVisual.LiShuwenEHitNituEffect, caster, -1, null, 1.50f, nituPos, backRot);
            if (nitu != null) { nitu.Scale = 1.45f * scaleMult; nitu.SetSequence(0); }

            if (nituOnly) return;

            var stomp = SpawnTimed(AbilityVisual.LiShuwenEHitStompEffect, caster, -1, null, 2.55f, stompPos, backRot);
            if (stomp != null) { stomp.Scale = 1.55f * scaleMult; stomp.SetSequence(0); }

            if (victimVisible)
                SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, caster, targetId, victim, 1.20f, Wc3ChestEffectScale * scaleMult);
            if (soundEntry != null) PlaySound(soundEntry, LiShuwenEHitSound);
            else if (victimVisible) PlaySound(victim, LiShuwenEHitSound);
        }

        void SpawnLiShuwenEHit(Entry casterEntry, Unit caster, int targetId, float scaleMult = 1f, bool nituOnly = false)
        {
            if (casterEntry.Transform == null) return;
            var facing = new Vector3(caster.Facing.X, 0f, caster.Facing.Y);
            var dir = facing.sqrMagnitude > 1e-6f ? facing.normalized : casterEntry.Transform.forward;
            SpawnLiShuwenEHitAt(casterEntry, caster, casterEntry.Transform.position, dir, targetId, scaleMult, nituOnly);
        }

        void SpawnLiShuwenEWallHit(Simulation drawnWorld, Unit caster, int targetId, bool fullImpact = false, Entry soundEntry = null)
        {
            if ((uint)targetId >= (uint)entries.Count) return;
            var victim = entries[targetId];
            if (victim.HiddenByFog || victim.Transform == null || !victim.Transform.gameObject.activeSelf) return;

            var victimUnit = drawnWorld?.GetUnit(targetId);
            Vector3 pos;
            if (victimUnit != null) pos = WorldScale.ToWorld(victimUnit.Position);
            else { pos = victim.Transform.position; pos.y = WorldScale.GroundY(pos.x, pos.z); }
            var rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            SpawnWc3ChestEffect(AbilityVisual.LiShuwenEHitEnemyEffect, caster, targetId, victim, 1.20f);

            var stomp = SpawnTimed(AbilityVisual.LiShuwenEWallStompEffect, caster, -1, null, 1.50f, pos, rot);
            if (stomp != null) { stomp.Scale = 0.80f; stomp.SetSequence(0); }

            if (fullImpact)
            {
                var burstStomp = SpawnTimed(AbilityVisual.LiShuwenEHitStompEffect, caster, -1, null, 2.55f, pos, rot);
                if (burstStomp != null) { burstStomp.Scale = 1.55f; burstStomp.SetSequence(0); }
                if (soundEntry != null) PlaySound(soundEntry, LiShuwenEHitSound);
                else PlaySound(victim, LiShuwenEHitSound);
            }
        }

        LiShuwenECloneRig EnsureLiShuwenCloneRig(ref LiShuwenECloneRig slot, Entry e, string rigName)
        {
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            if (prefab == null) return null;
            if (slot != null && slot.Root != null && slot.Prefab == prefab)
                return slot;
            if (slot?.Root != null)
            {
                if (Application.isPlaying) Destroy(slot.Root);
                else DestroyImmediate(slot.Root);
                slot = null;
            }
            if (ikkiAfterimageShader == null) ikkiAfterimageShader = Shader.Find("Fbt/ParticleModel");
            if (ikkiAfterimageShader == null) return null;

            var root = Instantiate(prefab, transform);
            root.name = rigName;
            var anim = root.GetComponent<Animation>();
            if (anim != null)
            {
                anim.playAutomatically = false;
                anim.Stop();
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
            }
            var bg = root.GetComponent<Bodygroups>();
            if (bg == null) bg = root.AddComponent<Bodygroups>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                var mats = rend.sharedMaterials;
                for (int m = 0; m < mats.Length; m++) mats[m] = GetOrCreateAfterimageMaterial(mats[m]);
                rend.sharedMaterials = mats;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            root.SetActive(false);
            slot = new LiShuwenECloneRig
            {
                Prefab = prefab,
                Root = root,
                Animation = anim,
                Bodygroups = bg,
                Renderers = renderers,
            };
            return slot;
        }

        LiShuwenECloneRig EnsureLiShuwenECloneRig(Entry e, LiShuwenLoadoutView lv) =>
            EnsureLiShuwenCloneRig(ref lv.ECloneRig, e, "LiShuwen E Clone");

        void SampleAndTintLiShuwenClone(LiShuwenECloneRig rig, string clip, Vector3 pos, Quaternion rot, float clipTime, float alpha)
        {
            if (rig?.Root == null) return;
            rig.Root.transform.SetPositionAndRotation(pos, rot);
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            if (rig.Animation != null && !string.IsNullOrEmpty(clip) && rig.Animation[clip] is AnimationState st)
            {
                float sampleTime = st.length > 0f ? Mathf.Clamp(clipTime, 0f, st.length) : clipTime;
                rig.Bodygroups?.ApplyAt(st.clip, sampleTime);
                st.enabled = true;
                st.weight = 1f;
                st.time = sampleTime;
                rig.Animation.Sample();
                st.enabled = false;
            }
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(AfterimageTintId, LiShuwenECloneTint);
            block.SetColor(AfterimageGlowId, LiShuwenECloneGlow);
            block.SetFloat(AfterimageAlphaId, alpha);
            for (int r = 0; r < rig.Renderers.Length; r++)
                if (rig.Renderers[r] != null) rig.Renderers[r].SetPropertyBlock(block);
        }

        void SampleAndTintLiShuwenEClone(LiShuwenECloneRig rig, Vector3 pos, Quaternion rot, float clipTime, float alpha) =>
            SampleAndTintLiShuwenClone(rig, LiShuwenECloneClip, pos, rot, clipTime, alpha);

        void ShowLiShuwenEClone(Entry e, int entryIndex, LiShuwenLoadoutView lv, Simulation drawnWorld, Unit unit, LiShuwenE eAb,
            bool usePredicted, bool hidden, bool own, float interpT)
        {
            long worldTick = drawnWorld?.Tick ?? -1;
            bool cloneVisible = eAb.CloneStage != LiShuwenECloneStage.None
                ? (!hidden || IsPointVisible(eAb.ClonePos))
                : (!hidden || (lv.ECloneHasPos && IsPointVisible(WorldScale.ToSim(lv.ECloneRenderPos))));

            if (eAb.CloneCastSeq == 0 || (!usePredicted && eAb.CloneCastSeq < lv.SeenECloneCastSeq))
                lv.SeenECloneCastSeq = eAb.CloneCastSeq;
            if (eAb.CloneCastSeq > lv.SeenECloneCastSeq)
            {
                lv.SeenECloneCastSeq = eAb.CloneCastSeq;
                lv.ECloneClipTime = 0f;
                lv.ECloneAlpha = 0.05f;
                lv.ECloneHoldRemaining = 0f;
                lv.ECloneFadeRemaining = 0f;
                lv.ECloneTrail.Reset();
                lv.EClonePrevSimPos = eAb.CloneStart;
                lv.ECloneCurrSimPos = eAb.CloneStart;
                lv.ECloneSampleTick = worldTick;
                lv.ECloneSampleSpan = 1;
                lv.ECloneRenderPos = WorldScale.ToWorld(eAb.CloneStart);
                lv.ECloneEndTargetPos = lv.ECloneRenderPos;
                lv.ECloneRenderRot = WorldScale.ToRotation(eAb.CloneDir, Quaternion.identity);
                lv.ECloneHasPos = true;
            }

            if (eAb.CloneLaunchSeq == 0 || (!usePredicted && eAb.CloneLaunchSeq < lv.SeenECloneLaunchSeq))
                lv.SeenECloneLaunchSeq = eAb.CloneLaunchSeq;
            if (eAb.CloneLaunchSeq > lv.SeenECloneLaunchSeq)
            {
                lv.SeenECloneLaunchSeq = eAb.CloneLaunchSeq;
                if (lv.ECloneClipTime < LiShuwenECloneDashStartTime)
                    lv.ECloneClipTime = LiShuwenECloneDashStartTime;
                lv.ECloneAlpha = LiShuwenECloneMaxAlpha;
                lv.ECloneHoldRemaining = 0f;
                lv.ECloneFadeRemaining = 0f;
                lv.ECloneTrail.Reset();
                lv.EClonePrevSimPos = eAb.CloneStart;
                lv.ECloneCurrSimPos = eAb.ClonePos;
                lv.ECloneSampleTick = worldTick;
                lv.ECloneSampleSpan = 1;
                var startWorld = WorldScale.ToWorld(eAb.CloneStart);
                var startRot = WorldScale.ToRotation(eAb.CloneDir, lv.ECloneRenderRot);
                lv.ECloneRenderPos = startWorld;
                lv.ECloneEndTargetPos = startWorld;
                lv.ECloneRenderRot = startRot;
                lv.ECloneHasPos = true;
                if (!hidden || IsPointVisible(eAb.CloneStart))
                    ShowLiShuwenEExecuteAt(unit, startWorld, startRot, 0.95f);
            }

            if (eAb.CloneHitSeq == 0 || (!usePredicted && eAb.CloneHitSeq < lv.SeenECloneHitSeq))
                lv.SeenECloneHitSeq = eAb.CloneHitSeq;
            if (eAb.CloneHitSeq > lv.SeenECloneHitSeq)
            {
                lv.SeenECloneHitSeq = eAb.CloneHitSeq;
                var hitWorld = WorldScale.ToWorld(eAb.CloneHitPos);
                var dir3 = new Vector3(eAb.CloneDir.X, 0f, eAb.CloneDir.Y);
                lv.ECloneRenderRot = WorldScale.ToRotation(eAb.CloneDir, lv.ECloneRenderRot);
                if (!lv.ECloneHasPos)
                {
                    lv.ECloneRenderPos = hitWorld;
                    lv.ECloneHasPos = true;
                }
                if (!hidden || IsPointVisible(eAb.CloneHitPos))
                    SpawnLiShuwenEHitAt(!hidden ? e : null, unit, hitWorld, dir3, eAb.CloneHitTargetId, 0.95f, nituOnly: true);
            }

            if (eAb.CloneEndSeq == 0 || (!usePredicted && eAb.CloneEndSeq < lv.SeenECloneEndSeq))
                lv.SeenECloneEndSeq = eAb.CloneEndSeq;
            if (eAb.CloneEndSeq > lv.SeenECloneEndSeq)
            {
                lv.SeenECloneEndSeq = eAb.CloneEndSeq;
                if (lv.ECloneHasPos && cloneVisible)
                {
                    // Glide smoothly into the contact point at dash speed instead of hard-snapping on impact.
                    lv.ECloneEndTargetPos = WorldScale.ToWorld(eAb.ClonePos);
                    float cloneSimSpeed = eAb.CloneSpeed > 1e-3f ? eAb.CloneSpeed : eAb.DashSpeed;
                    lv.ECloneEndMoveSpeed = Mathf.Max(1f, cloneSimSpeed * unit.DashSpeedMultiplier) * WorldScale.MetersPerUnit;
                    lv.ECloneHoldRemaining = LiShuwenECloneHoldSeconds;
                    lv.ECloneFadeRemaining = LiShuwenECloneFadeSeconds;
                }
            }

            float dt = frameDt * unit.TimeScale;
            var stage = eAb.CloneStage;
            if (stage == LiShuwenECloneStage.Windup || (stage == LiShuwenECloneStage.Dashing && eAb.CloneDelay > 1e-4f))
            {
                lv.EClonePrevSimPos = eAb.ClonePos;
                lv.ECloneCurrSimPos = eAb.ClonePos;
                lv.ECloneSampleTick = worldTick;
                lv.ECloneSampleSpan = 1;
                lv.ECloneRenderPos = WorldScale.ToWorld(eAb.ClonePos);
                lv.ECloneEndTargetPos = lv.ECloneRenderPos;
                lv.ECloneRenderRot = WorldScale.ToRotation(eAb.CloneDir, lv.ECloneRenderRot);
                lv.ECloneHasPos = true;
                lv.ECloneClipTime = Mathf.Min(LiShuwenECloneDashStartTime, lv.ECloneClipTime + dt * LiShuwenECloneWindupRate);
                lv.ECloneAlpha = Mathf.MoveTowards(lv.ECloneAlpha, LiShuwenECloneMaxAlpha, frameDt * 12f);
                if (cloneVisible)
                {
                    var rig = EnsureLiShuwenECloneRig(e, lv);
                    SampleAndTintLiShuwenEClone(rig, lv.ECloneRenderPos, lv.ECloneRenderRot, lv.ECloneClipTime, lv.ECloneAlpha);
                }
                else if (lv.ECloneRig?.Root != null && lv.ECloneRig.Root.activeSelf)
                {
                    lv.ECloneRig.Root.SetActive(false);
                }
            }
            else if (stage == LiShuwenECloneStage.Dashing)
            {
                if (worldTick != lv.ECloneSampleTick)
                {
                    long dtTicks = worldTick - lv.ECloneSampleTick;
                    if (dtTicks < 1 || dtTicks > SnapshotChunks.TicksPerSnapshot * 2 || !lv.ECloneHasPos)
                    {
                        lv.EClonePrevSimPos = eAb.ClonePos;
                        lv.ECloneSampleSpan = 1;
                    }
                    else
                    {
                        lv.EClonePrevSimPos = lv.ECloneCurrSimPos;
                        lv.ECloneSampleSpan = dtTicks;
                    }
                    lv.ECloneCurrSimPos = eAb.ClonePos;
                    lv.ECloneSampleTick = worldTick;
                }
                var simPos = System.Numerics.Vector2.Lerp(lv.EClonePrevSimPos, lv.ECloneCurrSimPos, Mathf.Clamp01(interpT / lv.ECloneSampleSpan));
                lv.ECloneRenderPos = WorldScale.ToWorld(simPos);
                lv.ECloneEndTargetPos = lv.ECloneRenderPos;
                lv.ECloneRenderRot = WorldScale.ToRotation(eAb.CloneDir, lv.ECloneRenderRot);
                lv.ECloneHasPos = true;
                lv.ECloneClipTime = Mathf.Max(LiShuwenECloneDashStartTime, lv.ECloneClipTime + dt * LiShuwenECloneDashRate);
                lv.ECloneAlpha = LiShuwenECloneMaxAlpha;
                if (cloneVisible)
                {
                    var rig = EnsureLiShuwenECloneRig(e, lv);
                    SampleAndTintLiShuwenEClone(rig, lv.ECloneRenderPos, lv.ECloneRenderRot, lv.ECloneClipTime, lv.ECloneAlpha);
                    StepLiShuwenAfterimageTrail(ref lv.ECloneTrail, e, entryIndex, unit, lv.ECloneRenderPos, lv.ECloneRenderRot,
                        LiShuwenECloneClip, lv.ECloneClipTime, LiShuwenECloneAfterimageSpacing,
                        startAlpha: 0.42f, fadeDelay: 0.04f, fadeDuration: 0.22f,
                        tint: LiShuwenECloneTint, glow: LiShuwenECloneGlow, hideWithOwner: false);
                }
                else
                {
                    lv.ECloneTrail.Reset();
                    if (lv.ECloneRig?.Root != null && lv.ECloneRig.Root.activeSelf)
                        lv.ECloneRig.Root.SetActive(false);
                }
            }
            else
            {
                lv.ECloneTrail.Reset();
                if (lv.ECloneLastStage == LiShuwenECloneStage.Windup && lv.ECloneFadeRemaining <= 0f)
                {
                    lv.HideEClone();
                }
                else if (lv.ECloneHoldRemaining > 0f || lv.ECloneFadeRemaining > 0f)
                {
                    if (!cloneVisible)
                    {
                        lv.HideEClone();
                    }
                    else
                    {
                        if (lv.ECloneEndMoveSpeed > 0f && dt > 0f)
                        {
                            var next = Vector3.MoveTowards(lv.ECloneRenderPos, lv.ECloneEndTargetPos, lv.ECloneEndMoveSpeed * dt);
                            next.y = WorldScale.GroundY(next.x, next.z);
                            lv.ECloneRenderPos = next;
                        }
                        if (lv.ECloneHoldRemaining > 0f)
                        {
                            lv.ECloneHoldRemaining = Mathf.Max(0f, lv.ECloneHoldRemaining - dt);
                            lv.ECloneAlpha = LiShuwenECloneMaxAlpha;
                        }
                        else
                        {
                            lv.ECloneFadeRemaining = Mathf.Max(0f, lv.ECloneFadeRemaining - dt);
                            lv.ECloneAlpha = LiShuwenECloneMaxAlpha * (lv.ECloneFadeRemaining / LiShuwenECloneFadeSeconds);
                        }
                        if (lv.ECloneAlpha <= 0.01f)
                            lv.HideEClone();
                        else
                            SampleAndTintLiShuwenEClone(EnsureLiShuwenECloneRig(e, lv),
                                lv.ECloneRenderPos, lv.ECloneRenderRot, lv.ECloneClipTime, lv.ECloneAlpha);
                    }
                }
                else
                {
                    lv.ECloneHasPos = false;
                    if (lv.ECloneRig?.Root != null && lv.ECloneRig.Root.activeSelf)
                        lv.ECloneRig.Root.SetActive(false);
                }
            }
            lv.ECloneLastStage = stage;
        }
    }
}
