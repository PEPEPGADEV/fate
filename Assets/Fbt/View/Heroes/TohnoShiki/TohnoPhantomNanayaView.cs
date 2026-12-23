using System;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only 3D &amp; VFX staging for Schizophrenia <see cref="TohnoSchizoKind.PhantomNanaya"/>:
    /// drives either a single aerial Nanaya ambush (&lt; 75 stacks) or a symmetric opposite-side twin Nanaya
    /// pincer ambush (75+ stacks) with independent partial-parry recoil, Tohno guard spin/lunge, and twin
    /// cross-slash fail impacts.
    /// </summary>
    internal sealed class TohnoPhantomNanayaView
    {
        // Exact 1-to-1 Nanaya F-W (NanayaFView.CueFinalStrike) + QTE clash VFX & SFX palette.
        const string SfxHeartbeat = "TohnoShiki/QY-T2";
        const string SfxFinalSlice = "TohnoShiki/QY-FKJ";
        const string SfxHeavySlam = "TohnoShiki/Hit-D2";
        const string SfxParryClash = "TohnoShiki/QY-ClaHit";
        const string SfxParrySlice = "TohnoShiki/214-KJ";
        const string SfxTohnoParryVoice = "TohnoShiki/YY-Q";

        const string VfxHitSlash = "particles/main/heroes/nanaya/nanaya_f2/test_part_small1.vpcf";
        const string MdxSprintRing = "war3mapimported/sprint_cast_base.mdx";
        const string MdxSonicCone = "war3mapimported/chongfeng2.mdx";
        const string MdxSlashArc = "war3mapimported/e_basicstrike_blue.mdx";
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxBurst = "war3mapimported/bbb.mdx";
        const string MdxGroundStomp = "war3mapimported/fuzzystomp.mdx";
        const string MdxPaBlood1 = "war3mapimported/phantomassassin_c1.mdx";
        const string MdxPaBlood2 = "war3mapimported/phantomassassin_c3a.mdx";

        static readonly Color FinalSlashTint = new Color(1.00f, 0.15f, 1.00f, 1.00f);
        static readonly Color GhostTint = Color.white;
        static readonly Color GhostGlow = new Color(0.32f, 0.36f, 0.44f, 1f);
        static readonly Color TohnoGhostTint = new Color(0.82f, 0.94f, 1.00f, 1f);
        static readonly Color TohnoGhostGlow = new Color(0.18f, 0.56f, 0.92f, 1f);
        static readonly Color ParryStarTint = new Color(0.45f, 0.94f, 1.00f, 1f);
        static readonly Color DangerGlintTint = new Color(1.00f, 0.24f, 0.34f, 1f);

        sealed class PhantomSlot
        {
            public TohnoComboCloneRig Rig;
            public bool LaunchVfxDone;
            public bool FailExitCloneDone;
            public int WinRecoilGhosts;
            public float HitStopRemaining;
            public bool HasLastGhostPos;
            public Vector3 LastGhostPos;

            public void ResetState()
            {
                LaunchVfxDone = false;
                FailExitCloneDone = false;
                WinRecoilGhosts = 0;
                HitStopRemaining = 0f;
                HasLastGhostPos = false;
            }

            public void DestroyRig()
            {
                if (Rig != null)
                {
                    Rig.DestroyRig();
                    Rig = null;
                }
                ResetState();
            }

            public bool TryStepGhostDistance(Vector3 curPos, float spacingMeters)
            {
                if (!HasLastGhostPos)
                {
                    LastGhostPos = curPos;
                    HasLastGhostPos = true;
                    return false;
                }
                float dist = Vector3.Distance(LastGhostPos, curPos);
                if (dist > 10f)
                {
                    LastGhostPos = curPos;
                    return false;
                }
                if (dist < spacingMeters)
                    return false;
                LastGhostPos = curPos;
                return true;
            }
        }

        readonly PhantomSlot primary = new PhantomSlot();
        readonly PhantomSlot secondary = new PhantomSlot();
        TohnoSchizoSubPhase lastSubPhase;
        float partialParryHoldRemaining;
        Vector3 lastParryDir = Vector3.forward;

        public void TickUnscaled(float udt)
        {
            if (udt <= 0f) return;
            if (primary.HitStopRemaining > 0f)
                primary.HitStopRemaining = Mathf.Max(0f, primary.HitStopRemaining - udt);
            if (secondary.HitStopRemaining > 0f)
                secondary.HitStopRemaining = Mathf.Max(0f, secondary.HitStopRemaining - udt);
            if (partialParryHoldRemaining > 0f)
                partialParryHoldRemaining = Mathf.Max(0f, partialParryHoldRemaining - udt);
        }

        public void Step(
            TohnoSchizophreniaView host,
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            TohnoSchizophreniaState s,
            float dt)
        {
            _ = dt;
            var prefab = owner != null ? owner.ResolveTohnoShikiModel(1) : null;
            if (prefab == null) return;

            var heroWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            bool enteredQte = lastSubPhase != TohnoSchizoSubPhase.FieldQte && s.SubPhase == TohnoSchizoSubPhase.FieldQte;
            if (enteredQte)
            {
                host.TriggerVisionShock(0.90f);
                host.PlayLocal2D(SfxHeartbeat, s.QteIsDouble ? 0.96f : 0.88f, pitch: s.QteIsDouble ? 1.16f : 1.12f);
            }

            var start1 = WorldScale.ToWorld(s.AnchorStartPos);
            var anchor1 = WorldScale.ToWorld(s.AnchorPos);
            var dir1 = HorizontalDir(heroWorld - start1, Vector3.forward);

            StepSlot(host, owner, unit, prefab, primary, "TohnoSchizoPhantomNanaya",
                heroWorld, anchor1, dir1, s, isParried: s.QteKey1Done, parryAge: s.Accumulator, enteredQte);

            if (s.QteIsDouble)
            {
                var anchor2 = WorldScale.ToWorld(s.GetPhantomSecondaryPos(unit));
                StepSlot(host, owner, unit, prefab, secondary, "TohnoSchizoPhantomNanaya_2",
                    heroWorld, anchor2, -dir1, s, isParried: s.QteKey2Done, parryAge: s.SecondaryAccum, enteredQte);
            }
            else if (secondary.Rig != null)
            {
                secondary.DestroyRig();
            }

            StepHeroPose(host, e, unit, heroWorld, dir1, s);
            lastSubPhase = s.SubPhase;
        }

        void StepSlot(
            TohnoSchizophreniaView host,
            UnitViews owner,
            Unit unit,
            GameObject prefab,
            PhantomSlot slot,
            string rigName,
            Vector3 heroWorld,
            Vector3 anchorWorld,
            Vector3 dirNorm,
            TohnoSchizophreniaState s,
            bool isParried,
            float parryAge,
            bool enteredQte)
        {
            if (slot.Rig == null)
            {
                slot.Rig = TohnoComboCloneRig.Spawn(prefab, rigName, isTohnoCaster: false);
                slot.ResetState();
            }
            if (slot.Rig?.Root == null) return;

            var baseYawRot = Quaternion.LookRotation(dirNorm, Vector3.up);
            float refGroundY = heroWorld.y;
            float heightY;
            float pitchDeg;
            float alpha;
            Color tint;
            Color glow;
            string clip;
            float clipTime;
            Vector3 worldPos = new Vector3(anchorWorld.x, refGroundY, anchorWorld.z);

            if (isParried)
            {
                // Independent parry-recoil arc (runs both mid-Double-QTE when 1 of 2 is parried and during Aftermath).
                float dur = Math.Max(0.10f, s.PhantomAftermathDuration);
                float u = Mathf.Clamp01(parryAge / dur);
                alpha = Mathf.Lerp(0.96f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.18f) / 0.82f)));
                slot.HasLastGhostPos = false;
                if (alpha <= 0.004f)
                {
                    if (slot.Rig.Root.activeSelf) slot.Rig.Root.SetActive(false);
                    return;
                }

                if (slot.HitStopRemaining > 0f)
                {
                    worldPos = new Vector3(heroWorld.x, refGroundY, heroWorld.z) - dirNorm * 1.35f;
                    heightY = 0.92f;
                    pitchDeg = 14f;
                    tint = new Color(0.86f, 0.96f, 1.00f, 1f);
                    glow = new Color(0.45f, 0.90f, 1.00f, 1f);
                    clip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "spell_throw_five", "stand_hit_1");
                    clipTime = 0.94f;
                }
                else
                {
                    float postU = Mathf.Clamp01((parryAge - 0.065f) / Math.Max(0.10f, dur - 0.065f));
                    float push = 1f - (1f - postU) * (1f - postU);
                    var clashBase = new Vector3(heroWorld.x, refGroundY, heroWorld.z) - dirNorm * 1.35f;
                    worldPos = clashBase - dirNorm * (push * 2.85f);
                    heightY = Mathf.Lerp(0.92f, 0.25f, postU) + Mathf.Sin(postU * Mathf.PI) * 0.42f;
                    pitchDeg = Mathf.Lerp(-16f, -4f, postU);
                    tint = new Color(0.76f, 0.94f, 1.00f, 1f);
                    glow = new Color(0.36f, 0.86f, 1.00f, 1f);
                    clip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "stand_hit_1", "stand", "spell_four");
                    clipTime = 0.04f + postU * 0.42f;

                    if (slot.WinRecoilGhosts < 2 && postU >= (slot.WinRecoilGhosts == 0 ? 0.14f : 0.36f))
                    {
                        slot.WinRecoilGhosts++;
                        host.SpawnAfterimage(prefab, new Vector3(worldPos.x, refGroundY + heightY, worldPos.z),
                            baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                            TohnoGhostTint, TohnoGhostGlow, 0.34f, startAlpha: 0.46f);
                    }
                }
            }
            else if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                heightY = Mathf.Lerp(3.10f, 1.45f, u);
                pitchDeg = Mathf.Lerp(12f, 16f, u);
                alpha = Mathf.Lerp(0.05f, 0.96f, Mathf.Clamp01(u * 2.8f));
                tint = Color.white;
                glow = new Color(0.24f, 0.28f, 0.36f, 1f);
                clip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "spell_throw_five", "spell_four", "attack");
                clipTime = clip == "spell_throw_five" ? Mathf.Lerp(0.45f, 0.78f, u) : (0.10f + u * 0.30f);
                slot.FailExitCloneDone = false;
                slot.WinRecoilGhosts = 0;

                if (!slot.LaunchVfxDone)
                {
                    slot.LaunchVfxDone = true;
                    var launchAir = new Vector3(worldPos.x, refGroundY + heightY + 0.55f, worldPos.z);
                    var vertRot = baseYawRot * Quaternion.Euler(-90f, 0f, 0f);
                    TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxSprintRing, launchAir, vertRot, 0.92f, 0.32f, destroyImmediate: true);
                    var launchBurst = TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxBurst, launchAir, vertRot, 0.52f, 0.32f, destroyImmediate: true);
                    if (launchBurst != null) { launchBurst.BindClock(unit.Id, 2.50f); launchBurst.TimeScale = 2.50f; }
                    TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxSonicCone, launchAir + dirNorm * 0.18f,
                        baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), 1.05f, 0.28f, destroyImmediate: true);
                }

                var airPos = new Vector3(worldPos.x, refGroundY + heightY, worldPos.z);
                if (slot.TryStepGhostDistance(airPos, spacingMeters: 0.85f))
                {
                    host.SpawnAfterimage(prefab, airPos, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                        GhostTint, GhostGlow, 0.38f, startAlpha: 0.56f);
                }
            }
            else if (s.SubPhase == TohnoSchizoSubPhase.FieldQte)
            {
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 0.5f;
                float ease = 1f - (1f - u) * (1f - u);
                heightY = Mathf.Lerp(1.45f, 0.85f, ease);
                pitchDeg = Mathf.Lerp(16f, 18f, ease);
                alpha = 0.96f;
                tint = Color.white;
                glow = new Color(0.28f, 0.32f, 0.42f, 1f);
                clip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "spell_throw_five", "spell_four", "attack");
                clipTime = clip == "spell_throw_five" ? Mathf.Lerp(0.78f, 0.98f, u) : (0.28f + u * 0.20f);
                slot.FailExitCloneDone = false;
                slot.WinRecoilGhosts = 0;

                var airPos = new Vector3(worldPos.x, refGroundY + heightY, worldPos.z);
                if (enteredQte)
                {
                    var glint = TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxStarFlash,
                        airPos + dirNorm * 0.45f + Vector3.up * 0.35f, baseYawRot, 1.05f, 0.30f, destroyImmediate: true);
                    glint?.SetTint(DangerGlintTint);
                }

                if (slot.TryStepGhostDistance(airPos, spacingMeters: 0.85f))
                {
                    host.SpawnAfterimage(prefab, airPos, baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f), clip, clipTime,
                        GhostTint, GhostGlow, 0.36f, startAlpha: 0.48f);
                }
            }
            else
            {
                // Fail Aftermath: exact Nanaya F-W flash-through (2.25 m past Tohno) + grounded spell_slam_five + exit clone!
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                bool inHitStop = slot.HitStopRemaining > 0f;
                alpha = Mathf.Lerp(0.96f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.18f) / 0.82f)));
                slot.HasLastGhostPos = false;

                float postElapsed = Mathf.Max(0f, s.Elapsed - 0.055f);
                float dashT = inHitStop ? 0.10f : Mathf.Clamp01(postElapsed / 0.14f);
                float dashEase = 1f - (1f - dashT) * (1f - dashT);
                var throughEnd = heroWorld + dirNorm * 2.25f;
                worldPos = Vector3.Lerp(anchorWorld, throughEnd, dashEase);
                worldPos.y = WorldScale.GroundY(worldPos.x, worldPos.z);
                heightY = Mathf.Lerp(0.85f, 0f, dashEase);
                pitchDeg = Mathf.Lerp(14f, 0f, dashEase);
                tint = Color.white;
                glow = GhostGlow;
                clip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "spell_slam_five", "spell_throw_six", "spell_six");
                clipTime = clip == "spell_slam_five" ? (0.24f + u * 0.34f) : 0.06f;

                if (!slot.FailExitCloneDone && !inHitStop)
                {
                    slot.FailExitCloneDone = true;
                    var clonePos = heroWorld + dirNorm * 0.65f;
                    clonePos.y = WorldScale.GroundY(clonePos.x, clonePos.z);
                    string exitClip = TohnoComboCloneRig.PickClip(slot.Rig.Anim, "spell_throw_six", "spell_six", "spell_four");
                    float exitTime = exitClip == "spell_throw_six" ? 0.06f : 0.22f;
                    host.SpawnAfterimage(prefab, clonePos, baseYawRot, exitClip, exitTime,
                        GhostTint, GhostGlow, 0.56f, startAlpha: 0.58f);
                }
            }

            if (!slot.Rig.Root.activeSelf) slot.Rig.Root.SetActive(true);
            var rot = baseYawRot * Quaternion.Euler(pitchDeg, 0f, 0f);
            slot.Rig.Root.transform.SetPositionAndRotation(new Vector3(worldPos.x, worldPos.y + heightY, worldPos.z), rot);
            slot.Rig.Sample(clip, clipTime);
            slot.Rig.SetTintedAlpha(alpha, tint, glow);
        }

        void StepHeroPose(
            TohnoSchizophreniaView host,
            UnitViews.Entry e,
            Unit unit,
            Vector3 heroWorld,
            Vector3 dir1,
            TohnoSchizophreniaState s)
        {
            if (TohnoSchizophreniaView.IsHeroBusyWithCombatSkill(unit) || e?.Transform == null)
                return;

            var heroToPrimaryRot = Quaternion.LookRotation(-dir1, Vector3.up);
            var heroToSecondaryRot = Quaternion.LookRotation(dir1, Vector3.up);

            if (s.SubPhase == TohnoSchizoSubPhase.Telegraph)
            {
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                if (unit.MoveTarget == null && u > 0.62f)
                {
                    float turnT = Mathf.SmoothStep(0f, 1f, (u - 0.62f) / 0.38f);
                    host.SetHeroPose(heroWorld, Vector3.zero, Quaternion.Slerp(e.Transform.rotation, heroToPrimaryRot, turnT), ownsAnim: false);
                }
                return;
            }

            if (s.SubPhase == TohnoSchizoSubPhase.FieldQte)
            {
                if (partialParryHoldRemaining > 0f)
                {
                    float u = 1f - Mathf.Clamp01(partialParryHoldRemaining / 0.22f);
                    float lungeCurve = u < 0.35f
                        ? Mathf.SmoothStep(0f, 1f, u / 0.35f)
                        : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.35f) / 0.65f);
                    var parryRot = Quaternion.LookRotation(lastParryDir, Vector3.up);
                    host.SetHeroPose(heroWorld, lastParryDir * (0.36f * lungeCurve), parryRot, ownsAnim: true);
                    return;
                }

                if (unit.MoveTarget == null && e.Animation != null)
                {
                    float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 0.5f;
                    float ease = 1f - (1f - u) * (1f - u);
                    string guardClip = e.Animation["attack_1"] != null ? "attack_1" : "attack";
                    bool ownsAnim = false;
                    if (e.Animation[guardClip] is AnimationState gst)
                    {
                        gst.wrapMode = WrapMode.ClampForever;
                        gst.time = Mathf.Lerp(0.10f, 0.18f, ease);
                        gst.speed = 0f;
                        if (e.Clip != guardClip || !e.Animation.IsPlaying(guardClip))
                        {
                            e.Animation.CrossFade(guardClip, 0.06f, PlayMode.StopSameLayer);
                            e.Clip = guardClip;
                        }
                        e.ActionBaseRate = 0f;
                        e.ActionRemaining = 0.08f;
                        e.PlayOutRate = -1f;
                        ownsAnim = true;
                    }
                    // Face remaining active Nanaya (spins 180° immediately after parrying the first of two!).
                    var faceRot = s.QteIsDouble && s.QteKey1Done && !s.QteKey2Done ? heroToSecondaryRot : heroToPrimaryRot;
                    host.SetHeroPose(heroWorld, Vector3.zero, faceRot, ownsAnim);
                }
                return;
            }

            if (s.SubPhase == TohnoSchizoSubPhase.Aftermath)
            {
                float u = s.Duration > 1e-4f ? Mathf.Clamp01(s.Elapsed / s.Duration) : 1f;
                bool won = s.QteLastJudge == QteJudge.Perfect || s.QteLastJudge == QteJudge.Good;
                if (won)
                {
                    float lungeCurve = u < 0.18f
                        ? Mathf.SmoothStep(0f, 1f, u / 0.18f)
                        : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.18f) / 0.82f);
                    float rotHold = u < 0.65f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.65f) / 0.35f);
                    var parryDir = lastParryDir.sqrMagnitude > 1e-4f ? lastParryDir : -dir1;
                    var parryRot = Quaternion.LookRotation(parryDir, Vector3.up);
                    host.SetHeroPose(heroWorld, parryDir * (0.42f * lungeCurve), Quaternion.Slerp(e.Transform.rotation, parryRot, rotHold), ownsAnim: u < 0.62f);
                }
                else
                {
                    float recoilCurve = u < 0.16f
                        ? Mathf.SmoothStep(0f, 1f, u / 0.16f)
                        : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.16f) / 0.84f);
                    float rotHold = u < 0.60f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.60f) / 0.40f);
                    var strikeDir = s.QteIsDouble && s.QteKey1Done && !s.QteKey2Done ? -dir1 : dir1;
                    var faceRot = Quaternion.LookRotation(-strikeDir, Vector3.up);
                    host.SetHeroPose(heroWorld, strikeDir * (0.38f * recoilCurve), Quaternion.Slerp(e.Transform.rotation, faceRot, rotHold), ownsAnim: u < 0.60f);
                }
            }
        }

        public void OnParryCue(
            TohnoSchizophreniaView host,
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            TohnoSchizophreniaState s,
            System.Numerics.Vector2 cueSimPos,
            bool isFinalWin)
        {
            var heroWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var anchorSim = cueSimPos != default ? cueSimPos : s.AnchorPos;
            var anchorW = WorldScale.ToWorld(anchorSim);
            var toDir = HorizontalDir(anchorW - heroWorld, HorizontalDir(heroWorld - WorldScale.ToWorld(s.AnchorStartPos), Vector3.forward));
            var clashRot = Quaternion.LookRotation(toDir, Vector3.up);
            var clashPos = heroWorld + toDir * 0.85f;
            const float clashHeight = 1.12f;

            lastParryDir = toDir;
            if (!isFinalWin)
                partialParryHoldRemaining = 0.22f;

            if (!s.QteIsDouble)
            {
                primary.HitStopRemaining = 0.065f;
                primary.WinRecoilGhosts = 0;
            }
            else
            {
                float d1 = System.Numerics.Vector2.DistanceSquared(anchorSim, s.AnchorPos);
                float d2 = System.Numerics.Vector2.DistanceSquared(anchorSim, s.GetPhantomSecondaryPos(unit));
                var hitSlot = d1 <= d2 ? primary : secondary;
                hitSlot.HitStopRemaining = 0.065f;
                hitSlot.WinRecoilGhosts = 0;
                if (isFinalWin)
                {
                    if (s.QteKey1Done && s.Accumulator < 0.08f && primary.HitStopRemaining <= 0f)
                        primary.HitStopRemaining = 0.065f;
                    if (s.QteKey2Done && s.SecondaryAccum < 0.08f && secondary.HitStopRemaining <= 0f)
                        secondary.HitStopRemaining = 0.065f;
                }
            }

            if (!TohnoSchizophreniaView.IsHeroBusyWithCombatSkill(unit) && e != null)
            {
                TohnoShikiLoadoutView.PlayClipAt(e, unit, "attack_1", 0.18f, 1.90f, isFinalWin ? 0.42f : 0.22f, 1.25f, 0.03f, fallbackClip: "attack");
                if (owner != null && e.ModelPrefab != null)
                {
                    owner.SpawnIkkiAfterimage(
                        e.ModelPrefab,
                        heroWorld,
                        clashRot,
                        "attack_1",
                        0.28f,
                        ownerEntryIndex: -1,
                        timeScale: unit.TimeScale,
                        animRate: 0f,
                        freezeDuration: 0.06f,
                        startAlpha: 0.50f,
                        fadeDelay: 0.04f,
                        fadeDuration: 0.28f,
                        tint: TohnoGhostTint,
                        glow: TohnoGhostGlow,
                        hideWithOwner: false);
                }
            }

            var star = TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxStarFlash, clashPos + Vector3.up * clashHeight, clashRot, 1.45f, 0.34f, destroyImmediate: true);
            star?.SetTint(ParryStarTint);
            var wave = TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxBurst, clashPos + Vector3.up * clashHeight, clashRot * Quaternion.Euler(-90f, 0f, 0f), 0.78f, 0.32f, destroyImmediate: true);
            if (wave != null)
            {
                wave.SetTint(ParryStarTint);
                wave.BindClock(unit.Id, 2.40f);
                wave.TimeScale = 2.40f;
            }

            float pitchBoost = (isFinalWin && s.QteIsDouble) ? 0.06f : 0f;
            GameHud.TriggerScreenFlash(new Color(0.68f, 0.96f, 1.00f, isFinalWin ? 0.28f : 0.20f), new Color(0.40f, 0.90f, 1.00f, 0f), 0.11f);
            host.PlayLocal2D(SfxTohnoParryVoice, isFinalWin ? 0.72f : 0.58f, pitch: 1.04f + pitchBoost);
            host.PlayLocal2D(SfxParryClash, 0.96f, pitch: 1.06f + pitchBoost);
            host.PlayLocal2D(SfxParrySlice, 0.84f, pitch: 1.08f + pitchBoost);
            TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxHitSpark, clashPos + Vector3.up * clashHeight, clashRot, 1.60f, 0.38f, destroyImmediate: true);
            TohnoSchizophreniaView.SpawnCleanSlashMdx(owner, unit, MdxSlashArc, clashPos + Vector3.up * (clashHeight - 0.10f), clashRot, 2.45f, 0.30f, 1.75f);
            FollowCamera.Shake(isFinalWin ? 1.65f : 1.35f, isFinalWin ? 0.12f : 0.10f);
        }

        public void OnFailCue(
            TohnoSchizophreniaView host,
            UnitViews owner,
            UnitViews.Entry e,
            Unit unit,
            TohnoSchizophreniaState s)
        {
            var heroWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            var startW = WorldScale.ToWorld(s.AnchorStartPos);
            var dashFwd1 = HorizontalDir(heroWorld - startW, Vector3.forward);

            bool hit1 = !s.QteIsDouble || !s.QteKey1Done;
            bool hit2 = s.QteIsDouble && !s.QteKey2Done;
            if (!hit1 && !hit2) hit1 = true;
            bool twinHit = hit1 && hit2;

            if (!TohnoSchizophreniaView.IsHeroBusyWithCombatSkill(unit) && e != null)
            {
                TohnoShikiLoadoutView.PlayClipAt(e, unit, "stand_hit_2", 0.04f, 1.10f, 0.44f, 1.00f, 0.02f, fallbackClip: "stand_hit_1");
                e.ActionIgnoresStun = true;
            }

            GameHud.TriggerScreenFlash(new Color(1.00f, 1.00f, 1.00f, twinHit ? 0.36f : 0.28f), new Color(1.00f, 1.00f, 1.00f, 0.00f), twinHit ? 0.14f : 0.11f);

            if (hit1)
            {
                primary.HitStopRemaining = 0.055f;
                SpawnSingleFailStrikeVfx(owner, unit, heroWorld, dashFwd1, WorldScale.ToWorld(s.AnchorPos) + Vector3.up * 1.45f);
            }
            if (hit2)
            {
                secondary.HitStopRemaining = 0.055f;
                SpawnSingleFailStrikeVfx(owner, unit, heroWorld, -dashFwd1, WorldScale.ToWorld(s.GetPhantomSecondaryPos(unit)) + Vector3.up * 1.45f);
            }

            TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxGroundStomp, heroWorld + Vector3.up * 0.04f, Quaternion.identity, twinHit ? 1.08f : 0.92f, 0.72f, destroyImmediate: true);
            var burst = owner != null
                ? owner.SpawnTimed(MdxBurst, unit, -1, null, 0.36f, heroWorld + Vector3.up * 0.06f, Quaternion.identity, destroyImmediate: true)
                : VfxPlayer.Play(MdxBurst, heroWorld + Vector3.up * 0.06f, Quaternion.identity);
            if (burst != null)
            {
                burst.Scale = twinHit ? 1.28f : 1.10f;
                burst.BindClock(unit.Id, 1.85f);
                burst.TimeScale = 1.85f;
            }

            host.PlayLocal2D(SfxFinalSlice, 0.90f, pitch: 1.00f);
            if (twinHit)
                host.PlayLocal2D(SfxFinalSlice, 0.78f, pitch: 1.15f);
            host.PlayLocal2D(SfxHeavySlam, twinHit ? 0.72f : 0.58f, pitch: twinHit ? 0.92f : 1.00f);
            FollowCamera.Shake(twinHit ? 2.20f : 1.75f, twinHit ? 0.16f : 0.14f);
        }

        public void Reset()
        {
            primary.DestroyRig();
            secondary.DestroyRig();
            lastSubPhase = TohnoSchizoSubPhase.None;
            partialParryHoldRemaining = 0f;
            lastParryDir = Vector3.forward;
        }

        static void SpawnSingleFailStrikeVfx(UnitViews owner, Unit unit, Vector3 heroWorld, Vector3 dashFwd, Vector3 diveOrigin)
        {
            var dashRot = Quaternion.LookRotation(dashFwd, Vector3.up);
            var hitCenter = heroWorld + Vector3.up * 0.95f;
            SpawnNanayaFinalHitSlash(owner, unit, heroWorld, dashFwd, diveOrigin);
            TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxHitSpark, hitCenter, dashRot, 1.30f, 0.38f, destroyImmediate: true);
            TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxPaBlood1, hitCenter, dashRot * Quaternion.Euler(0f, -90f, 0f), 0.88f, 0.52f, destroyImmediate: true);
            TohnoSchizophreniaView.SpawnLocalMdx(owner, unit, MdxPaBlood2, hitCenter, dashRot, 0.88f, 0.52f, destroyImmediate: true);

            var arc = owner != null
                ? owner.SpawnTimed(MdxSlashArc, unit, -1, null, 0.30f, heroWorld - dashFwd * 0.29f + Vector3.up * 0.81f, dashRot, destroyImmediate: true)
                : VfxPlayer.Play(MdxSlashArc, heroWorld - dashFwd * 0.29f + Vector3.up * 0.81f, dashRot);
            if (arc != null)
            {
                arc.Scale = 2.65f;
                arc.SetTint(FinalSlashTint);
                arc.BindClock(unit.Id, 1.75f);
                arc.TimeScale = 1.75f;
                arc.SetSuppressParticles(true);
            }
        }

        static void SpawnNanayaFinalHitSlash(UnitViews owner, Unit unit, Vector3 victimGround, Vector3 dashFwd, Vector3 diveOrigin)
        {
            var dir = dashFwd.sqrMagnitude > 1e-4f ? dashFwd.normalized : Vector3.forward;
            var victimChest = victimGround + Vector3.up * 1.05f;
            float downwardPitchRad = 36f * Mathf.Deg2Rad;
            var fromToVictim = victimChest - diveOrigin;
            float horiz = Mathf.Sqrt(fromToVictim.x * fromToVictim.x + fromToVictim.z * fromToVictim.z);
            if (horiz > 0.25f && horiz < 24f)
            {
                float realDrop = diveOrigin.y - victimChest.y;
                if (realDrop > 0f)
                    downwardPitchRad = Mathf.Clamp(Mathf.Atan2(realDrop, horiz), 30f * Mathf.Deg2Rad, 54f * Mathf.Deg2Rad);
            }

            var diveDir3D = (dir * Mathf.Cos(downwardPitchRad) - Vector3.up * Mathf.Sin(downwardPitchRad)).normalized;
            const float beamLength = 7.4f;
            var startPos = victimChest - diveDir3D * (beamLength * 0.533f);
            var endPos = victimChest + diveDir3D * (beamLength * 0.467f);
            var slashRot = Quaternion.LookRotation(dir, Vector3.up);

            var fx = owner != null
                ? owner.SpawnTimed(VfxHitSlash, unit, -1, null, 0.52f, victimChest, slashRot, destroyImmediate: false)
                : VfxPlayer.Play(VfxHitSlash, victimChest, slashRot);
            if (fx != null)
            {
                fx.SetControlPoint(3, startPos, slashRot);
                fx.SetControlPoint(5, endPos, slashRot);
            }
        }

        static Vector3 HorizontalDir(Vector3 vec, Vector3 fallback)
        {
            vec.y = 0f;
            return vec.sqrMagnitude > 1e-4f ? vec.normalized : fallback;
        }
    }
}
