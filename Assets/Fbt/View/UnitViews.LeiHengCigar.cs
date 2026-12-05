using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LeiHengCigarRig
        {
            public Transform CigarBone, HeadBone, MouthAnchor;
            public MeshRenderer EmberMr;
            public ParticleSystem SmokePs;
            public VfxPlayer.Effect ExhaleFx;
            public float ExhaleRemaining;
            public Vector3 LastCigarPos;
            public bool HasLastCigarPos, DragArmed, WasPaused;
        }

        // lei_heng.fbx "stand" (30 fps, f0..299): raises cigar f191..223, holds drag in mouth f224..256, pulls away & tilts head up f257..285.
        static readonly Vector3 LhCigarTipOffset = new Vector3(0f, 0.106f, 0.004f);
        static readonly Vector3 LhMouthOffset = new Vector3(0f, 0.008f, 0.128f);
        static readonly Quaternion LhMouthRot = Quaternion.Euler(-5f, 0f, 0f);
        const float LhSmokeDragStartSec = 224f / 30f;
        const float LhSmokeDragEndSec = 256f / 30f;
        const float LhSmokeExhaleSec = 263f / 30f;
        const float LhSmokeExhaleLifetime = 2.65f;

        GameObject lhPreviewActor;
        Animation lhPreviewAnim;
        string lhPreviewClip;
        LeiHengCigarRig lhPreviewCigar;
        float lhPreviewPhase;
        int lhPreviewLastFrame = -1;

        static void HideLeiHengCigarRig(LeiHengCigarRig rig, bool destroyExhale)
        {
            if (rig == null) return;
            SetRigActive(rig.EmberMr, false);
            StopPs(rig.SmokePs);
            if (rig.ExhaleFx != null)
            {
                rig.ExhaleFx.Attachment = null;
                if (destroyExhale) rig.ExhaleFx.Destroy();
                else if (rig.ExhaleFx.IsAlive) rig.ExhaleFx.Stop();
                rig.ExhaleFx = null;
            }
            rig.ExhaleRemaining = 0f;
            rig.HasLastCigarPos = rig.DragArmed = false;
        }

        static void CleanupLeiHengCigarRig(LeiHengCigarRig rig)
        {
            if (rig == null) return;
            HideLeiHengCigarRig(rig, destroyExhale: true);
            DestroyRigGo(rig.EmberMr);
            DestroyRigGo(rig.SmokePs);
            DestroyRigGo(rig.MouthAnchor);
            rig.EmberMr = null;
            rig.SmokePs = null;
            rig.MouthAnchor = null;
            rig.CigarBone = null;
            rig.HeadBone = null;
        }

        internal void SetPreviewActorFx(string loadout, GameObject actor, Animation anim, AnimationClip clip)
        {
            if (loadout != Loadouts.LeiHeng || actor == null) { ClearPreviewActorFx(); return; }
            bool justBound = lhPreviewActor != actor;
            if (justBound)
            {
                ClearPreviewActorFx();
                lhPreviewActor = actor;
                lhPreviewPhase = 0f;
                lhPreviewCigar = new LeiHengCigarRig();
                var all = actor.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name == "Cigar_B") lhPreviewCigar.CigarBone = all[i];
                    else if (all[i].name == "Head") lhPreviewCigar.HeadBone = all[i];
                }
                VfxPlayer.Precache(AbilityVisual.LeiHengCigarExhaleEffect);
            }
            lhPreviewAnim = anim;
            lhPreviewClip = clip != null ? clip.name : null;
            if (!justBound)
            {
                var cam = Camera.main;
                StepLeiHengPreviewCigar(cam != null ? cam.transform.rotation : Quaternion.identity);
            }
        }

        internal void ClearPreviewActorFx()
        {
            CleanupLeiHengCigarRig(lhPreviewCigar);
            lhPreviewCigar = null;
            lhPreviewActor = null;
            lhPreviewAnim = null;
            lhPreviewClip = null;
            lhPreviewLastFrame = -1;
        }

        void StepLeiHengPreviewCigar(Quaternion camRot)
        {
            if (lhPreviewCigar == null) return;
            if (lhPreviewActor == null || !lhPreviewActor.activeInHierarchy)
            {
                ClearPreviewActorFx();
                return;
            }
            int f = Time.frameCount;
            if (lhPreviewLastFrame == f) return;
            lhPreviewLastFrame = f;
            block ??= new MaterialPropertyBlock();
            EnsureLeiHengFxMaterials();
            lhPreviewPhase += Time.unscaledDeltaTime;
            StepLeiHengCigarRig(lhPreviewCigar, lhPreviewAnim, lhPreviewClip, null, lhPreviewPhase, inCombat: false, paused: false, clock: 1f, camRot);
        }

        void StepLeiHengCigarRig(LeiHengCigarRig rig, Animation anim, string currentClip, Unit unit, float phase, bool inCombat, bool paused, float clock, Quaternion camRot)
        {
            if (rig == null || rig.CigarBone == null) return;
            bool isPreview = unit == null;
            if (rig.EmberMr == null)
            {
                rig.EmberMr = CreateLeiHengRigRenderer(rig.CigarBone, "LeiHengCigarEmber", lhQuadMesh, lhSpriteAddMat, LhCigarTipOffset);
                if (isPreview) rig.EmberMr.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
            if (rig.SmokePs == null)
            {
                rig.SmokePs = CreateLeiHengPs(rig.CigarBone, "LeiHengCigarSmoke", LhCigarTipOffset, Quaternion.identity, lhCigarSmokePsMat, true,
                    0.85f, 1.35f, 0.03f, 0.08f, 0.055f, 0.095f, 7.5f, 28, ParticleSystemShapeType.Sphere, new Vector3(0.012f, 0f, 0f),
                    lhGradCigarSmoke, LhCurve3(0.45f, 0.45f, 1.35f, 2.25f), -0.14f, 0.22f, 2.4f, 0.45f, 0.8f);
                if (isPreview) rig.SmokePs.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            if (isPreview && rig.ExhaleFx != null)
            {
                if (!rig.ExhaleFx.IsAlive)
                {
                    rig.ExhaleFx = null;
                    rig.ExhaleRemaining = 0f;
                }
                else if (!paused)
                {
                    rig.ExhaleRemaining -= Time.unscaledDeltaTime;
                    if (rig.ExhaleRemaining <= 0f)
                    {
                        rig.ExhaleFx.Attachment = null;
                        rig.ExhaleFx.Stop();
                        rig.ExhaleFx = null;
                        rig.ExhaleRemaining = 0f;
                    }
                }
            }

            Vector3 cPos = rig.EmberMr.transform.position;
            bool jumped = rig.HasLastCigarPos && (cPos - rig.LastCigarPos).sqrMagnitude > 6.25f;
            rig.LastCigarPos = cPos;
            rig.HasLastCigarPos = true;

            float dragGlow = 0f;
            var standSt = currentClip == "stand" && anim != null ? anim["stand"] : null;
            bool smokingStand = standSt != null && anim.IsPlaying("stand") && standSt.weight > 0.5f && standSt.length > LhSmokeExhaleSec;
            if (smokingStand)
            {
                float loopTime = Mathf.Repeat(standSt.time, standSt.length);
                if (loopTime >= LhSmokeDragStartSec && loopTime <= LhSmokeDragEndSec)
                    dragGlow = Mathf.Sin(((loopTime - LhSmokeDragStartSec) / (LhSmokeDragEndSec - LhSmokeDragStartSec)) * Mathf.PI);

                if (loopTime >= LhSmokeDragStartSec && loopTime < LhSmokeExhaleSec)
                    rig.DragArmed = true;
                else if (loopTime >= LhSmokeExhaleSec && rig.DragArmed && !paused)
                {
                    rig.DragArmed = false;
                    TriggerLeiHengCigarExhale(rig, unit);
                }
                else if (loopTime < LhSmokeDragStartSec)
                    rig.DragArmed = false;
            }
            else
            {
                rig.DragArmed = false;
            }

            if (jumped) rig.SmokePs.Clear(true);
            if ((jumped || unit?.Dash != null) && rig.ExhaleFx != null && rig.ExhaleFx.IsAlive)
            {
                rig.ExhaleFx.Attachment = null;
                rig.ExhaleFx.Stop();
                rig.ExhaleFx = null;
                rig.ExhaleRemaining = 0f;
            }

            SetRigActive(rig.EmberMr, true);
            float breath = 0.5f + 0.5f * Mathf.Sin(phase * (inCombat ? 3.8f : 1.7f));
            float emberScale = Mathf.Lerp(0.055f, inCombat ? 0.095f : 0.075f, breath) + dragGlow * 0.032f;
            float emberIntensity = Mathf.Lerp(1.05f, inCombat ? 2.15f : 1.55f, breath) + dragGlow * 1.35f;
            rig.EmberMr.transform.rotation = camRot;
            rig.EmberMr.transform.localScale = Vector3.one * emberScale;
            ApplyLhSpriteMpb(rig.EmberMr, "FX_Tex_Fire", new Color(4.2f, 2.2f, 0.55f, 1f), new Color(2.6f, 0.35f, 0.04f, 1f), emberIntensity);
            SyncLeiHengPs(rig.SmokePs, true, paused, rig.WasPaused, clock);
            rig.WasPaused = paused;
        }

        void TriggerLeiHengCigarExhale(LeiHengCigarRig rig, Unit unit)
        {
            if (rig.HeadBone == null) return;
            if (rig.ExhaleFx != null)
            {
                rig.ExhaleFx.Attachment = null;
                if (rig.ExhaleFx.IsAlive) rig.ExhaleFx.Destroy();
                rig.ExhaleFx = null;
                rig.ExhaleRemaining = 0f;
            }
            if (rig.MouthAnchor == null)
            {
                var go = new GameObject("LeiHengMouthAnchor");
                if (unit == null) go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.SetParent(rig.HeadBone, false);
                go.transform.SetLocalPositionAndRotation(LhMouthOffset, LhMouthRot);
                rig.MouthAnchor = go.transform;
            }
            Vector3 pos = rig.MouthAnchor.position;
            Quaternion rot = rig.MouthAnchor.rotation;
            if (unit != null)
            {
                rig.ExhaleFx = SpawnTimed(AbilityVisual.LeiHengCigarExhaleEffect, unit, unit.Id, rig.MouthAnchor, LhSmokeExhaleLifetime, pos, rot);
            }
            else
            {
                rig.ExhaleFx = VfxPlayer.Play(AbilityVisual.LeiHengCigarExhaleEffect, pos, rot);
                if (rig.ExhaleFx != null)
                {
                    rig.ExhaleFx.Attachment = rig.MouthAnchor;
                    rig.ExhaleRemaining = LhSmokeExhaleLifetime;
                }
            }
        }
    }
}
