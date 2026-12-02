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
        const float LiShuwenECloneAfterimageInterval = 0.03f;
        static readonly Color LiShuwenECloneTint = new Color(1.06f, 1.12f, 1.24f, 1f);
        static readonly Color LiShuwenECloneGlow = new Color(0.95f, 0.90f, 0.72f, 0.58f);

        LiShuwenECloneRig EnsureLiShuwenECloneRig(Entry e, LiShuwenLoadoutView lv)
        {
            var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
            if (prefab == null) return null;
            if (lv.ECloneRig != null && lv.ECloneRig.Root != null && lv.ECloneRig.Prefab == prefab)
                return lv.ECloneRig;
            if (lv.ECloneRig?.Root != null)
            {
                if (Application.isPlaying) Destroy(lv.ECloneRig.Root);
                else DestroyImmediate(lv.ECloneRig.Root);
                lv.ECloneRig = null;
            }
            if (ikkiAfterimageShader == null) ikkiAfterimageShader = Shader.Find("Fbt/ParticleModel");
            if (ikkiAfterimageShader == null) return null;

            var root = Instantiate(prefab, transform);
            root.name = "LiShuwen E Clone";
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
            lv.ECloneRig = new LiShuwenECloneRig
            {
                Prefab = prefab,
                Root = root,
                Animation = anim,
                Bodygroups = bg,
                Renderers = renderers,
            };
            return lv.ECloneRig;
        }

        void SampleAndTintLiShuwenEClone(LiShuwenECloneRig rig, Vector3 pos, Quaternion rot, float clipTime, float alpha)
        {
            if (rig?.Root == null) return;
            rig.Root.transform.SetPositionAndRotation(pos, rot);
            if (!rig.Root.activeSelf) rig.Root.SetActive(true);
            if (rig.Animation != null && rig.Animation[LiShuwenECloneClip] is AnimationState st)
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

        static Vector3 GroundedSimToWorld(System.Numerics.Vector2 simPos)
        {
            var p = WorldScale.ToWorld(simPos);
            p.y = WorldScale.GroundY(p.x, p.z);
            return p;
        }

        static Quaternion CloneDirToRot(System.Numerics.Vector2 dir, Quaternion fallback)
        {
            var v = new Vector3(dir.X, 0f, dir.Y);
            return v.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(v) : fallback;
        }

        void ShowLiShuwenEClone(Entry e, int entryIndex, LiShuwenLoadoutView lv, Unit unit, LiShuwenE eAb,
            bool usePredicted, bool hidden, bool own)
        {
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
                lv.ECloneAfterimageAccum = -1f;
                lv.ECloneRenderPos = GroundedSimToWorld(eAb.CloneStart);
                lv.ECloneRenderRot = CloneDirToRot(eAb.CloneDir, Quaternion.identity);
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
                lv.ECloneAfterimageAccum = -1f;
                var startWorld = GroundedSimToWorld(eAb.CloneStart);
                var startRot = CloneDirToRot(eAb.CloneDir, lv.ECloneRenderRot);
                lv.ECloneRenderPos = startWorld;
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
                var hitWorld = GroundedSimToWorld(eAb.CloneHitPos);
                var dir3 = new Vector3(eAb.CloneDir.X, 0f, eAb.CloneDir.Y);
                lv.ECloneRenderPos = hitWorld;
                lv.ECloneRenderRot = CloneDirToRot(eAb.CloneDir, lv.ECloneRenderRot);
                lv.ECloneHasPos = true;
                if (!hidden || IsPointVisible(eAb.CloneHitPos))
                    SpawnLiShuwenEHitAt(!hidden ? e : null, unit, hitWorld, dir3, eAb.CloneHitTargetId, 0.95f);
                if (own && !hidden)
                    FollowCamera.Shake(8.0f, 0.18f);
            }

            if (eAb.CloneEndSeq == 0 || (!usePredicted && eAb.CloneEndSeq < lv.SeenECloneEndSeq))
                lv.SeenECloneEndSeq = eAb.CloneEndSeq;
            if (eAb.CloneEndSeq > lv.SeenECloneEndSeq)
            {
                lv.SeenECloneEndSeq = eAb.CloneEndSeq;
                if (lv.ECloneHasPos && cloneVisible)
                {
                    lv.ECloneRenderPos = GroundedSimToWorld(eAb.ClonePos);
                    lv.ECloneHoldRemaining = LiShuwenECloneHoldSeconds;
                    lv.ECloneFadeRemaining = LiShuwenECloneFadeSeconds;
                }
            }

            float dt = frameDt * unit.TimeScale;
            var stage = eAb.CloneStage;
            if (stage == LiShuwenECloneStage.Windup)
            {
                lv.ECloneRenderPos = GroundedSimToWorld(eAb.ClonePos);
                lv.ECloneRenderRot = CloneDirToRot(eAb.CloneDir, lv.ECloneRenderRot);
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
                var targetWorld = GroundedSimToWorld(eAb.ClonePos);
                lv.ECloneRenderPos = lv.ECloneHasPos && dt > 0f
                    ? Vector3.Lerp(lv.ECloneRenderPos, targetWorld, Mathf.Clamp01(frameDt * 35f))
                    : targetWorld;
                lv.ECloneRenderPos.y = WorldScale.GroundY(lv.ECloneRenderPos.x, lv.ECloneRenderPos.z);
                lv.ECloneRenderRot = CloneDirToRot(eAb.CloneDir, lv.ECloneRenderRot);
                lv.ECloneHasPos = true;
                lv.ECloneClipTime = Mathf.Max(LiShuwenECloneDashStartTime, lv.ECloneClipTime + dt * LiShuwenECloneDashRate);
                lv.ECloneAlpha = LiShuwenECloneMaxAlpha;
                if (cloneVisible)
                {
                    var rig = EnsureLiShuwenECloneRig(e, lv);
                    SampleAndTintLiShuwenEClone(rig, lv.ECloneRenderPos, lv.ECloneRenderRot, lv.ECloneClipTime, lv.ECloneAlpha);

                    bool spawnNow = lv.ECloneAfterimageAccum < 0f;
                    if (spawnNow) lv.ECloneAfterimageAccum = 0f;
                    else lv.ECloneAfterimageAccum += dt;
                    if (spawnNow || lv.ECloneAfterimageAccum >= LiShuwenECloneAfterimageInterval)
                    {
                        lv.ECloneAfterimageAccum %= LiShuwenECloneAfterimageInterval;
                        var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                        SpawnIkkiAfterimage(prefab, lv.ECloneRenderPos, lv.ECloneRenderRot, LiShuwenECloneClip, lv.ECloneClipTime,
                            entryIndex, unit.TimeScale, animRate: 0f, freezeDuration: 0f,
                            startAlpha: 0.42f, fadeDelay: 0.04f, fadeDuration: 0.22f,
                            tint: LiShuwenECloneTint, glow: LiShuwenECloneGlow);
                    }
                }
                else if (lv.ECloneRig?.Root != null && lv.ECloneRig.Root.activeSelf)
                {
                    lv.ECloneRig.Root.SetActive(false);
                }
            }
            else
            {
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
                else if (lv.ECloneRig?.Root != null && lv.ECloneRig.Root.activeSelf)
                {
                    lv.ECloneRig.Root.SetActive(false);
                }
            }
            lv.ECloneLastStage = stage;
        }
    }
}
