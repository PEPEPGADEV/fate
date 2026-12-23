using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LiShuwenGWorldFx
        {
            public GameObject Root;
            public Transform[] Layers;
            public Vector3[] BaseScales;
            public float Elapsed;
            public float Duration;
            public int ClockUnitId;
            public bool IsBeam;
        }

        static Mesh liGQuadMesh;
        static Texture2D liGSoftBeamTex;
        static Texture2D liGBlastDomeTex;
        static Texture2D liGBlastRimTex;
        static Texture2D liGPierceLanceTex;
        static Material liGGoldCoreMat, liGGoldHaloMat, liGCrimsonCoreMat, liGCrimsonHaloMat;
        static Material liGBlastCoreMat, liGBlastRimMat, liGBackWakeMat;
        static Texture2D liGSumiEKanjiTex;
        static bool liGSumiEKanjiLoaded;

        struct FrozenComboVictim
        {
            public int VictimId;
            public string Clip;
            public float Time;
            public float RecoilPitchDeg;
        }

        readonly List<LiShuwenGWorldFx> liShuwenGWorldFx = new List<LiShuwenGWorldFx>(4);
        readonly List<Renderer> sumiERendererScratch = new List<Renderer>(32);
        readonly List<FrozenComboVictim> sumiEFrozenVictims = new List<FrozenComboVictim>(4);

        bool sumiEScreenPending;
        bool sumiEScreenActive;
        float sumiEIntensity, sumiECrimsonTint, sumiEVignette, sumiEFlash;
        float sumiEStampZesshou, sumiEStampMouko, sumiEStampKouhaizan, sumiEPhase, sumiEEmbers;
        Vector4 sumiEAnim, sumiEInk;
        bool sumiECoolPalette;

        static Texture2D LoadLiShuwenSumiEKanji()
        {
            if (!liGSumiEKanjiLoaded)
            {
                liGSumiEKanjiLoaded = true;
                liGSumiEKanjiTex = Resources.Load<Texture2D>("LiShuwenSumiEKanji");
            }
            return liGSumiEKanjiTex;
        }

        void QueueLiShuwenGSumiEScreenFx(Entry casterEntry, LiShuwenCombo combo)
        {
            sumiERendererScratch.Clear();
            float elapsed = combo.StageProgress * combo.StageDuration;

            if (combo.Stage == LiShuwenComboStage.Chamber)
            {
                float p = combo.StageProgress;
                float crimsonLvl = p < 0.30f ? 0.28f
                    : (p < 0.67f ? Mathf.Lerp(0.32f, 0.72f, Mathf.SmoothStep(0f, 1f, (p - 0.30f) / 0.14f))
                        : Mathf.Lerp(0.76f, 0.58f, (p - 0.67f) / 0.33f));
                sumiEScreenPending = true;
                sumiEIntensity = 0f;
                sumiECrimsonTint = crimsonLvl;
                sumiEVignette = p < 0.30f ? 0.68f : 0.86f;
                sumiEFlash = 0f;
                sumiEStampZesshou = sumiEStampMouko = sumiEStampKouhaizan = 0f;
                sumiEPhase = elapsed;
                sumiEEmbers = p >= 0.67f ? Mathf.Lerp(1.15f, 0.55f, (p - 0.67f) / 0.33f) : 0f;
                sumiEAnim = new Vector4(-1f, -1f, -1f, 0f);
                sumiEInk = new Vector4(-1f, 0f, 0.38f, 0f);
                sumiECoolPalette = false;
                return;
            }

            if (combo.Stage == LiShuwenComboStage.StrikeImpact)
            {
                float p = combo.StageProgress;
                if (p >= 0.59f)
                {
                    CollectSilhouetteRenderers(casterEntry, sumiERendererScratch);
                    if (combo.VictimId >= 0 && combo.VictimId < entries.Count)
                        CollectSilhouetteRenderers(entries[combo.VictimId], sumiERendererScratch);
                }
                float whiteFlash = p >= 0.59f && p < 0.67f
                    ? Mathf.Pow(1f - Mathf.Clamp01((p - 0.59f) / 0.08f), 1.6f) * 0.96f
                    : 0f;
                sumiEScreenPending = true;
                sumiEIntensity = 0f;
                sumiECrimsonTint = p < 0.59f ? Mathf.Lerp(0.56f, 0.74f, p / 0.59f) : 0.92f;
                sumiEVignette = p < 0.59f ? 0.84f : 0.94f;
                sumiEFlash = whiteFlash;
                sumiEStampZesshou = sumiEStampMouko = sumiEStampKouhaizan = 0f;
                sumiEPhase = elapsed;
                sumiEEmbers = p < 0.59f ? Mathf.Lerp(0.85f, 1.25f, p / 0.59f) : Mathf.Lerp(0.85f, 0.38f, (p - 0.59f) / 0.41f);
                sumiEAnim = new Vector4(-1f, -1f, -1f, 0f);
                sumiEInk = new Vector4(-1f, 0f, p < 0.59f ? 0.48f : Mathf.Lerp(0.82f, 0.92f, (p - 0.59f) / 0.41f), 0f);
                sumiECoolPalette = false;
                return;
            }

            if (combo.Stage == LiShuwenComboStage.CrimsonPierce)
            {
                // Stage 5 (step_129_shot_2..5): Pitch-dark burnt-crimson void with masked fighters lit cleanly & sparse drifting sparks!
                CollectSilhouetteRenderers(casterEntry, sumiERendererScratch);
                if (combo.VictimId >= 0 && combo.VictimId < entries.Count)
                    CollectSilhouetteRenderers(entries[combo.VictimId], sumiERendererScratch);
                float preWhite = combo.StageDuration > 0.10f
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - (combo.StageDuration - 0.07f)) / 0.07f))
                    : 0f;
                sumiEScreenPending = true;
                sumiEIntensity = 0f;
                sumiECrimsonTint = 0.98f;
                sumiEVignette = 0.96f;
                sumiEFlash = preWhite * 0.96f;
                sumiEStampZesshou = sumiEStampMouko = sumiEStampKouhaizan = 0f;
                sumiEPhase = elapsed;
                sumiEEmbers = Mathf.Lerp(0.34f, 0.16f, combo.StageProgress);
                sumiEAnim = new Vector4(-1f, -1f, -1f, 0f);
                sumiEInk = new Vector4(-1f, 0f, 0.96f, 0f);
                sumiECoolPalette = false;
                return;
            }

            // Stage 6 (FGO exact 35-frame Sumi-E choreography):
            //   0.00..0.10: entry white flash -> 0.10 Zesshou slam -> 0.30 Mouko starburst + 0.38 brief wash ->
            //   0.68 Kouhaizan vertical fire flare -> 1.42..1.54 wet-ink cloud bleed + black spikes ->
            //   1.54 blinding white shatter flash -> 1.54..1.98 radial black ink splash/smoke (zero kanji!) ->
            //   1.98..2.18 stark silent hold -> 2.18..2.55 silhouettes smoothly fade gray -> pale -> pure white!
            CollectSilhouetteRenderers(casterEntry, sumiERendererScratch);
            if (combo.VictimId >= 0 && combo.VictimId < entries.Count)
                CollectSilhouetteRenderers(entries[combo.VictimId], sumiERendererScratch);

            float dur = Mathf.Max(1.80f, combo.StageDuration);
            float shatterAt = Mathf.Clamp(combo.SumiEDetonateTime, 1.10f, dur - 0.70f);
            float bleedStart = shatterAt - 0.12f;
            float silFadeStart = dur - 0.37f;
            float whiteExitStart = dur - 0.18f;

            float entryFlash = Mathf.Pow(1f - Mathf.Clamp01(elapsed / 0.11f), 1.8f) * 0.96f;
            float moukoWash = elapsed >= 0.36f && elapsed < 0.48f
                ? Mathf.Sin(Mathf.Clamp01((elapsed - 0.36f) / 0.12f) * Mathf.PI) * 0.38f : 0f;
            float shatterFlash = elapsed >= shatterAt && elapsed < shatterAt + 0.12f
                ? Mathf.Pow(1f - Mathf.Clamp01((elapsed - shatterAt) / 0.12f), 1.7f) * 1.0f : 0f;
            float exitWhite = elapsed >= whiteExitStart
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - whiteExitStart) / Mathf.Max(0.05f, dur - whiteExitStart))) : 0f;

            bool beforeShatter = elapsed < shatterAt;
            float zAge = elapsed >= 0.10f ? elapsed - 0.10f : -1f;
            float mAge = elapsed >= 0.30f ? elapsed - 0.30f : -1f;
            float kAge = elapsed >= 0.68f ? elapsed - 0.68f : -1f;
            float bleed = beforeShatter && elapsed >= bleedStart
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - bleedStart) / 0.12f)) : 0f;
            float inkExpAge = elapsed >= shatterAt ? elapsed - shatterAt : -1f;
            float silFade = elapsed >= silFadeStart
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - silFadeStart) / Mathf.Max(0.10f, dur - silFadeStart - 0.03f))) : 0f;

            sumiEScreenPending = true;
            sumiEIntensity = 1f;
            sumiECrimsonTint = 0f;
            sumiEVignette = 0.92f;
            sumiEFlash = Mathf.Clamp01(Mathf.Max(Mathf.Max(entryFlash, moukoWash), Mathf.Max(shatterFlash, exitWhite)));
            sumiEStampZesshou = beforeShatter && zAge >= 0f ? Mathf.Clamp01(zAge / 0.04f) : 0f;
            sumiEStampMouko = beforeShatter && mAge >= 0f ? Mathf.Clamp01(mAge / 0.04f) : 0f;
            sumiEStampKouhaizan = beforeShatter && kAge >= 0f ? Mathf.Clamp01(kAge / 0.04f) : 0f;
            sumiEPhase = elapsed;
            sumiEEmbers = elapsed < 1.10f ? (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.80f) / 0.30f))) * 0.92f : 0f;
            sumiEAnim = new Vector4(zAge, mAge, kAge, bleed);
            sumiEInk = new Vector4(inkExpAge, silFade, 0f, 0f);
            sumiECoolPalette = false;
        }

        internal void QueueCinematicScreenFx(
            IReadOnlyList<Renderer> maskRenderers,
            float impactIntensity,
            float impactInvert,
            float gradeTint,
            float vignette,
            float flash,
            float bgDark,
            float embers,
            float inkExplosionAge,
            float phase,
            bool coolPalette = false)
        {
            if (sumiEScreenPending) return;
            sumiERendererScratch.Clear();
            if (maskRenderers != null && (impactIntensity > 0.001f || bgDark > 0.55f))
            {
                for (int i = 0; i < maskRenderers.Count; i++)
                {
                    var r = maskRenderers[i];
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy)
                        sumiERendererScratch.Add(r);
                }
            }
            sumiEScreenPending = true;
            sumiEIntensity = Mathf.Clamp01(impactIntensity);
            sumiECrimsonTint = Mathf.Clamp01(gradeTint);
            sumiEVignette = Mathf.Clamp01(vignette);
            sumiEFlash = Mathf.Clamp01(flash);
            sumiEStampZesshou = 0f;
            sumiEStampMouko = 0f;
            sumiEStampKouhaizan = 0f;
            sumiEPhase = phase;
            sumiEEmbers = Mathf.Clamp01(embers);
            sumiEAnim = new Vector4(-1f, -1f, -1f, 0f);
            sumiEInk = new Vector4(inkExplosionAge, 0f, Mathf.Clamp01(bgDark), Mathf.Clamp01(impactInvert));
            sumiECoolPalette = coolPalette;
        }

        void QueueMangaImpactScreenFx(
            Entry casterEntry,
            System.Collections.Generic.IReadOnlyList<MetalBatComboVictim> victims,
            float impactIntensity,
            float impactInvert,
            float crimsonTint,
            float vignette,
            float flash,
            float bgDark,
            float embers,
            float inkExplosionAge,
            float phase)
        {
            // Yield cleanly if a higher-priority full Sumi-E calligraphy freeze is already queued this frame.
            if (sumiEScreenPending) return;
            sumiERendererScratch.Clear();
            if (impactIntensity > 0.001f || bgDark > 0.55f)
            {
                CollectSilhouetteRenderers(casterEntry, sumiERendererScratch);
                if (victims != null)
                {
                    for (int i = 0; i < victims.Count; i++)
                    {
                        int vid = victims[i].UnitId;
                        if (vid >= 0 && vid < entries.Count)
                            CollectSilhouetteRenderers(entries[vid], sumiERendererScratch);
                    }
                }
            }

            sumiEScreenPending = true;
            sumiEIntensity = Mathf.Clamp01(impactIntensity);
            sumiECrimsonTint = Mathf.Clamp01(crimsonTint);
            sumiEVignette = Mathf.Clamp01(vignette);
            sumiEFlash = Mathf.Clamp01(flash);
            sumiEStampZesshou = 0f;
            sumiEStampMouko = 0f;
            sumiEStampKouhaizan = 0f;
            sumiEPhase = phase;
            sumiEEmbers = Mathf.Clamp01(embers);
            sumiEAnim = new Vector4(-1f, -1f, -1f, 0f);
            sumiEInk = new Vector4(inkExplosionAge, 0f, Mathf.Clamp01(bgDark), Mathf.Clamp01(impactInvert));
            sumiECoolPalette = false;
        }

        static void CollectSilhouetteRenderers(Entry e, List<Renderer> output)
        {
            if (e?.Renderers == null || e.Transform == null || !e.Transform.gameObject.activeSelf) return;
            for (int i = 0; i < e.Renderers.Length; i++)
            {
                var r = e.Renderers[i];
                if (r != null && r != e.Ring && r.enabled && r.gameObject.activeInHierarchy)
                    output.Add(r);
            }
        }

        void QueueLiShuwenGFrozenVictim(int victimId, LiShuwenGComboViewState gs, float recoilPitchDeg)
        {
            if ((uint)victimId >= (uint)entries.Count || gs == null) return;
            var vEntry = entries[victimId];
            if (vEntry?.Animation == null) return;

            if (gs.FrozenVictimId != victimId || string.IsNullOrEmpty(gs.FrozenVictimClip))
            {
                string clip = !string.IsNullOrEmpty(vEntry.Clip) && vEntry.Clip != "death"
                    ? vEntry.Clip
                    : ResolveClip(vEntry.Animation, "stand");
                if (string.IsNullOrEmpty(clip)) return;
                float clipTime = vEntry.Animation[clip] is AnimationState st ? st.time : 0f;
                gs.FrozenVictimId = victimId;
                gs.FrozenVictimClip = clip;
                gs.FrozenVictimTime = clipTime;
            }

            sumiEFrozenVictims.Add(new FrozenComboVictim
            {
                VictimId = victimId,
                Clip = gs.FrozenVictimClip,
                Time = gs.FrozenVictimTime,
                RecoilPitchDeg = recoilPitchDeg,
            });
        }

        void RestoreLiShuwenGFrozenVictimRotation(int victimId)
        {
            if ((uint)victimId >= (uint)entries.Count) return;
            var tr = entries[victimId]?.Transform;
            if (tr == null) return;
            var flatFwd = new Vector3(tr.forward.x, 0f, tr.forward.z);
            if (flatFwd.sqrMagnitude > 1e-4f)
                tr.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);
        }

        void ApplyFrozenComboVictims()
        {
            for (int i = 0; i < sumiEFrozenVictims.Count; i++)
            {
                var fv = sumiEFrozenVictims[i];
                if ((uint)fv.VictimId >= (uint)entries.Count) continue;
                var vEntry = entries[fv.VictimId];
                if (vEntry?.Animation == null || string.IsNullOrEmpty(fv.Clip)) continue;
                var st = vEntry.Animation[fv.Clip];
                if (st == null) continue;

                // Hold the victim dead-still in their standing/staggered pose even after a lethal SumiE detonation
                // and tilt them slightly backward as they recoil/drift away from Li Shuwen's outstretched palm!
                vEntry.DeathElapsed = -1f;
                vEntry.Clip = fv.Clip;
                st.wrapMode = WrapMode.ClampForever;
                st.speed = 0f;
                st.time = st.length > 0f ? Mathf.Clamp(fv.Time, 0f, st.length) : fv.Time;
                vEntry.Animation.Play(fv.Clip, PlayMode.StopAll);
                vEntry.Bodygroups?.ApplyAt(st.clip, st.time);
                vEntry.Animation.Sample();

                if (vEntry.Transform != null && fv.RecoilPitchDeg > 0.01f)
                {
                    var flatFwd = new Vector3(vEntry.Transform.forward.x, 0f, vEntry.Transform.forward.z);
                    if (flatFwd.sqrMagnitude > 1e-4f)
                        vEntry.Transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up)
                            * Quaternion.Euler(-fv.RecoilPitchDeg, 0f, 0f);
                }
            }
            sumiEFrozenVictims.Clear();
        }

        void CommitSumiEScreenFx()
        {
            ApplyFrozenComboVictims();
            StepLiShuwenGComboWorldFx(wasWorldPaused);

            if (sumiEScreenPending)
            {
                sumiEScreenActive = sumiEIntensity > 0.05f;
                HoverOutlineRenderFeature.SetSumiE(
                    sumiERendererScratch,
                    LoadLiShuwenSumiEKanji(),
                    sumiEIntensity,
                    sumiECrimsonTint,
                    sumiEVignette,
                    sumiEFlash,
                    sumiEStampZesshou,
                    sumiEStampMouko,
                    sumiEStampKouhaizan,
                    sumiEPhase,
                    sumiEEmbers,
                    sumiEAnim,
                    sumiEInk,
                    sumiECoolPalette);
                sumiEScreenPending = false;
            }
            else
            {
                sumiEScreenActive = false;
                if (HoverOutlineRenderFeature.HasSumiE)
                    HoverOutlineRenderFeature.ClearSumiE();
            }
        }

        void ClearSumiEScreenFx()
        {
            for (int i = 0; i < liShuwenGWorldFx.Count; i++)
                if (liShuwenGWorldFx[i]?.Root != null) Destroy(liShuwenGWorldFx[i].Root);
            liShuwenGWorldFx.Clear();
            sumiERendererScratch.Clear();
            sumiEFrozenVictims.Clear();
            sumiEScreenPending = false;
            sumiEScreenActive = false;
            sumiECoolPalette = false;
            if (HoverOutlineRenderFeature.HasSumiE)
                HoverOutlineRenderFeature.ClearSumiE();
        }

        void QueueLiShuwenSideCamera(Entry casterEntry, LiShuwenGComboViewState gs, LiShuwenCombo combo, Simulation drawnWorld)
        {
            var victimPos = combo.VictimId >= 0 && combo.VictimId < entries.Count && entries[combo.VictimId]?.Transform != null
                ? entries[combo.VictimId].Transform.position
                : WorldScale.ToWorld(combo.VictimAnchor);
            var casterPos = casterEntry?.Transform != null ? casterEntry.Transform.position : victimPos;
            var lineDir = new Vector3(combo.AttackDir.X, 0f, combo.AttackDir.Y);
            if (lineDir.sqrMagnitude < 1e-4f) lineDir = Vector3.left;
            else lineDir.Normalize();

            // Always lock strictly to Cross(lineDir, Up) (+1: Li Shuwen on RIGHT facing LEFT toward victim on LEFT).
            // Never flip to -1 mid-combo or over bridge railings; MapWorld occluder fade keeps buildings transparent cleanly.
            var sideDir = Vector3.Cross(lineDir, Vector3.up);
            if (sideDir.sqrMagnitude < 1e-4f) sideDir = Vector3.back;
            else sideDir.Normalize();

            float maxClearMeters = 6.2f;
            if (combo.Stage != LiShuwenComboStage.SumiEFreeze && drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
            {
                float navClear = MeasureSideCameraNavClearance(drawnWorld.Nav, combo.VictimAnchor, sideDir, 620f) * WorldScale.MetersPerUnit;
                maxClearMeters = Mathf.Clamp(navClear - 0.35f, 2.35f, 6.2f);
            }

            ComputeLiShuwenSideCameraFrame(
                combo.Stage, combo.StageProgress, combo.SumiEDriftProgress, casterPos, victimPos, lineDir, sideDir, maxClearMeters,
                out var camPos, out var lookTarget, out float smoothRate);

            // Crisp anime camera cuts on: (1) entering StrikeImpact tight fist close-up (0:06.50),
            // and (2) pulling wide right under the Beat 3 white detonation flash (0:07.75)!
            bool snapCut = (combo.Stage == LiShuwenComboStage.StrikeImpact
                && (combo.StageProgress < 0.06f || (combo.StageProgress >= 0.59f && combo.StageProgress < 0.65f)));

            QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
                SnapOnEnter = true,
                SnapImmediate = snapCut,
            });
        }

        internal static void ComputeLiShuwenSideCameraFrame(
            LiShuwenComboStage stage,
            float progress,
            float sumiEDrift,
            Vector3 casterPos,
            Vector3 victimPos,
            Vector3 lineDir,
            Vector3 sideDir,
            float maxClearMeters,
            out Vector3 camPos,
            out Vector3 lookTarget,
            out float smoothRate)
        {
            Vector3 flatSide = new Vector3(sideDir.x, 0f, sideDir.z);
            flatSide = flatSide.sqrMagnitude > 1e-4f ? flatSide.normalized : Vector3.back;
            Vector3 flatLine = new Vector3(lineDir.x, 0f, lineDir.z);
            flatLine = flatLine.sqrMagnitude > 1e-4f ? flatLine.normalized : Vector3.left;

            // Calibrated for Main Camera 60 deg vertical FOV so fighters fill ~50-70% screen height cleanly above the bottom HUD bar!
            float sideDist, height, alongOffset, lookHeight;
            switch (stage)
            {
                case LiShuwenComboStage.Chamber:
                {
                    // Shoulder slow-mo arrival & high-knee slow-mo hold (tight dramatic mid-shot 2.85->2.60m),
                    // widening cleanly on the foot-stomp fiery eruption (p>=0.66 -> 3.72m, step_95_shot_4)!
                    if (progress < 0.65f)
                    {
                        float tighten = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - 0.30f) / 0.32f));
                        sideDist = Mathf.Min(Mathf.Lerp(2.85f, 2.60f, tighten), maxClearMeters);
                        height = Mathf.Lerp(1.24f, 1.18f, tighten);
                        alongOffset = -0.06f;
                        lookHeight = 1.08f;
                        smoothRate = 10f;
                    }
                    else
                    {
                        float widen = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - 0.65f) / 0.15f));
                        // Heavy physical vertical camera SLAM DROP impulse right when his foot hits the ground (p=0.67..0.85)!
                        float stompT = Mathf.Clamp01((progress - 0.67f) / 0.18f);
                        float slamDrop = stompT > 0f && stompT < 1f
                            ? -Mathf.Sin(stompT * Mathf.PI * 1.5f) * Mathf.Exp(-stompT * 3.8f) * 0.32f
                            : 0f;
                        sideDist = Mathf.Min(Mathf.Lerp(2.60f, 3.75f, widen), maxClearMeters);
                        height = Mathf.Lerp(1.18f, 1.32f, widen) + slamDrop;
                        alongOffset = Mathf.Lerp(-0.06f, 0.08f, widen);
                        lookHeight = 1.06f + slamDrop * 0.65f;
                        smoothRate = 22f;
                    }
                    break;
                }
                case LiShuwenComboStage.StrikeImpact:
                {
                    if (progress < 0.59f)
                    {
                        // Tight upper-body close-up creeping slowly closer during the slow-mo fist hold (0:06.50-0:07.50, step_95_shot_6 -> step_107_shot_3)!
                        float creep = Mathf.Clamp01((progress - 0.08f) / 0.51f);
                        sideDist = Mathf.Min(Mathf.Lerp(2.42f, 2.18f, creep), maxClearMeters);
                        height = 1.20f;
                        alongOffset = -0.02f;
                        lookHeight = 1.12f;
                        smoothRate = 8f;
                    }
                    else
                    {
                        // Instant anime wide cut under the 0:07.75 white flash to show the colossal crimson-rimmed shockwave cone & golden rear jet!
                        sideDist = Mathf.Min(4.05f, maxClearMeters);
                        height = 1.26f;
                        alongOffset = 0.42f;
                        lookHeight = 1.06f;
                        smoothRate = 18f;
                    }
                    break;
                }
                case LiShuwenComboStage.CrimsonPierce:
                    // Crisp wide crimson profile framing both separated fighters and the full-screen piercing beam (0:09).
                    sideDist = Mathf.Min(4.25f, maxClearMeters);
                    height = 1.24f;
                    alongOffset = 0.50f;
                    lookHeight = 1.05f;
                    smoothRate = 11f;
                    break;
                case LiShuwenComboStage.SumiEFreeze:
                default:
                    // Iconic FGO Sumi-E silhouette framing: big crisp fighters centered cleanly in the bright gap
                    // between Mouko (left-center) and Zesshou (right), gently widening as the victim recoils back (0:10-0:12)!
                    sideDist = Mathf.Lerp(3.75f, 4.35f, sumiEDrift);
                    height = 1.18f;
                    alongOffset = Mathf.Lerp(-0.32f, -0.06f, sumiEDrift);
                    lookHeight = 0.92f;
                    smoothRate = 18f;
                    break;
            }

            Vector3 anchor = Vector3.Lerp(victimPos, casterPos, 0.48f);
            Vector3 desiredXZ = anchor + flatSide * sideDist + flatLine * alongOffset;
            float camGround = WorldScale.GroundY(desiredXZ.x, desiredXZ.z);
            float baseY = stage == LiShuwenComboStage.SumiEFreeze ? anchor.y : Mathf.Max(anchor.y, camGround);
            camPos = new Vector3(desiredXZ.x, baseY + height, desiredXZ.z);
            lookTarget = new Vector3(anchor.x, anchor.y + lookHeight, anchor.z);
        }

        void SpawnLiShuwenGImpactPillar(int clockUnitId, Vector3 groundCenter, Vector3 dir3, float duration)
        {
            if (!EnsureLiShuwenGComboFxAssets()) return;
            var root = new GameObject("LiShuwenGImpactPillar");
            root.transform.position = groundCenter;
            root.transform.rotation = dir3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir3.normalized, Vector3.up) : Quaternion.identity;

            var layers = new Transform[4];
            var baseScales = new Vector3[4];
            layers[0] = AddLiGQuad(root.transform, "CoreA", liGGoldCoreMat, new Vector3(0f, 3.6f, 0f), Quaternion.identity, new Vector3(1.18f, 7.2f, 1f));
            layers[1] = AddLiGQuad(root.transform, "CoreB", liGGoldCoreMat, new Vector3(0f, 3.6f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1.18f, 7.2f, 1f));
            layers[2] = AddLiGQuad(root.transform, "HaloA", liGGoldHaloMat, new Vector3(0f, 4.0f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(3.40f, 8.2f, 1f));
            layers[3] = AddLiGQuad(root.transform, "HaloB", liGGoldHaloMat, new Vector3(0f, 4.0f, 0f), Quaternion.Euler(0f, -45f, 0f), new Vector3(3.40f, 8.2f, 1f));
            for (int i = 0; i < layers.Length; i++) baseScales[i] = layers[i].localScale;

            liShuwenGWorldFx.Add(new LiShuwenGWorldFx
            {
                Root = root,
                Layers = layers,
                BaseScales = baseScales,
                Duration = Mathf.Max(0.10f, duration),
                ClockUnitId = clockUnitId,
                IsBeam = false,
            });
        }

        void SpawnLiShuwenGPierceBeam(int clockUnitId, Vector3 beamOrigin, Vector3 beamDir, float duration)
        {
            if (!EnsureLiShuwenGComboFxAssets()) return;
            var dir = beamDir.sqrMagnitude > 1e-6f ? beamDir.normalized : Vector3.forward;
            var root = new GameObject("LiShuwenGPierceBeam");
            // Starts RIGHT AT Li Shuwen's fist and blasts forward through the victim with turbulent flared energy (ZERO white bar behind his back!).
            const float lanceLen = 12.5f;
            root.transform.position = beamOrigin;
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            var fwdCenter = new Vector3(0f, 0f, lanceLen * 0.5f);
            var backCenter = new Vector3(0f, 0f, -1.15f);
            var layers = new Transform[6];
            var baseScales = new Vector3[6];
            layers[0] = AddLiGQuad(root.transform, "CoreH", liGCrimsonCoreMat, fwdCenter, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.24f, lanceLen, 1f));
            layers[1] = AddLiGQuad(root.transform, "CoreV", liGCrimsonCoreMat, fwdCenter, Quaternion.Euler(0f, 90f, 90f), new Vector3(0.24f, lanceLen, 1f));
            layers[2] = AddLiGQuad(root.transform, "HaloH", liGCrimsonHaloMat, fwdCenter, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.86f, lanceLen, 1f));
            layers[3] = AddLiGQuad(root.transform, "HaloV", liGCrimsonHaloMat, fwdCenter, Quaternion.Euler(0f, 90f, 90f), new Vector3(0.86f, lanceLen, 1f));
            // Subtle warm dark-crimson backlit air-wake behind Li Shuwen's shoulder (matches step_129_shot_4/5, no white bar!).
            layers[4] = AddLiGQuad(root.transform, "BackWakeV", liGBackWakeMat, backCenter, Quaternion.Euler(0f, 90f, -90f), new Vector3(1.15f, 2.2f, 1f));
            layers[5] = AddLiGQuad(root.transform, "BackWakeH", liGBackWakeMat, backCenter, Quaternion.Euler(-90f, 0f, 0f), new Vector3(1.15f, 2.2f, 1f));
            for (int i = 0; i < layers.Length; i++) baseScales[i] = layers[i].localScale;

            liShuwenGWorldFx.Add(new LiShuwenGWorldFx
            {
                Root = root,
                Layers = layers,
                BaseScales = baseScales,
                Duration = Mathf.Max(0.10f, duration),
                ClockUnitId = clockUnitId,
                IsBeam = true,
            });
        }

        void SpawnLiShuwenGBlastCone(int clockUnitId, Vector3 fistWorld, Vector3 dir3, float duration)
        {
            if (!EnsureLiShuwenGComboFxAssets()) return;
            var dir = dir3.sqrMagnitude > 1e-6f ? dir3.normalized : Vector3.forward;
            var root = new GameObject("LiShuwenGBlastCone");
            // Huge blinding white-core, deep crimson-rimmed parabolic shockwave dome blasting forward through the victim (0:08.00-0:08.25)!
            const float coneLen = 7.8f;
            root.transform.position = fistWorld + dir * (coneLen * 0.48f);
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            var layers = new Transform[4];
            var baseScales = new Vector3[4];
            layers[0] = AddLiGQuad(root.transform, "RimV", liGBlastRimMat, Vector3.zero, Quaternion.Euler(0f, 90f, 90f), new Vector3(5.6f, coneLen, 1f));
            layers[1] = AddLiGQuad(root.transform, "RimH", liGBlastRimMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(5.6f, coneLen, 1f));
            layers[2] = AddLiGQuad(root.transform, "CoreV", liGBlastCoreMat, Vector3.zero, Quaternion.Euler(0f, 90f, 90f), new Vector3(3.9f, coneLen * 0.96f, 1f));
            layers[3] = AddLiGQuad(root.transform, "CoreH", liGBlastCoreMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(3.9f, coneLen * 0.96f, 1f));
            for (int i = 0; i < layers.Length; i++) baseScales[i] = layers[i].localScale;

            liShuwenGWorldFx.Add(new LiShuwenGWorldFx
            {
                Root = root,
                Layers = layers,
                BaseScales = baseScales,
                Duration = Mathf.Max(0.10f, duration),
                ClockUnitId = clockUnitId,
                IsBeam = false,
            });
        }

        void SpawnLiShuwenGBackJet(int clockUnitId, Vector3 hipWorld, Vector3 backDir3, float duration)
        {
            if (!EnsureLiShuwenGComboFxAssets()) return;
            var dir = backDir3.sqrMagnitude > 1e-6f ? backDir3.normalized : Vector3.back;
            var root = new GameObject("LiShuwenGBackJet");
            // Razor-sharp golden-white rear exhaust jet shooting horizontally behind Li Shuwen's hip (0:08.00-0:08.25)!
            const float jetLen = 5.4f;
            root.transform.position = hipWorld + dir * (jetLen * 0.50f);
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            var layers = new Transform[4];
            var baseScales = new Vector3[4];
            layers[0] = AddLiGQuad(root.transform, "JetCoreV", liGGoldCoreMat, Vector3.zero, Quaternion.Euler(0f, 90f, 90f), new Vector3(0.42f, jetLen, 1f));
            layers[1] = AddLiGQuad(root.transform, "JetCoreH", liGGoldCoreMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.42f, jetLen, 1f));
            layers[2] = AddLiGQuad(root.transform, "JetHaloV", liGGoldHaloMat, Vector3.zero, Quaternion.Euler(0f, 90f, 90f), new Vector3(1.15f, jetLen, 1f));
            layers[3] = AddLiGQuad(root.transform, "JetHaloH", liGGoldHaloMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(1.15f, jetLen, 1f));
            for (int i = 0; i < layers.Length; i++) baseScales[i] = layers[i].localScale;

            liShuwenGWorldFx.Add(new LiShuwenGWorldFx
            {
                Root = root,
                Layers = layers,
                BaseScales = baseScales,
                Duration = Mathf.Max(0.10f, duration),
                ClockUnitId = clockUnitId,
                IsBeam = false,
            });
        }

        static Transform AddLiGQuad(Transform parent, string name, Material mat, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = liGQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        void StepLiShuwenGComboWorldFx(bool worldPaused)
        {
            if (liShuwenGWorldFx.Count == 0) return;
            for (int i = liShuwenGWorldFx.Count - 1; i >= 0; i--)
            {
                var fx = liShuwenGWorldFx[i];
                if (fx.Root == null)
                {
                    liShuwenGWorldFx.RemoveAt(i);
                    continue;
                }
                if (!worldPaused && frameDt > 0f)
                    fx.Elapsed += frameDt * ResolveUnitClock(fx.ClockUnitId);

                float p = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                if (p >= 1f)
                {
                    Destroy(fx.Root);
                    liShuwenGWorldFx.RemoveAt(i);
                    continue;
                }

                float widthMult;
                if (fx.IsBeam)
                {
                    // Continuous FGO afterglow thinning curve (1.24s across Beat 3 -> CrimsonPierce):
                    // emerges inside blast (1.15 -> 0.85) -> settles into sleek razor beam (0.85 -> 0.40) -> whisper-thin ember thread (0.40 -> 0.14)!
                    float thin = p < 0.36f ? Mathf.Lerp(1.18f, 0.85f, p / 0.36f)
                        : (p < 0.78f ? Mathf.Lerp(0.85f, 0.40f, (p - 0.36f) / 0.42f)
                            : Mathf.Lerp(0.40f, 0.12f, (p - 0.78f) / 0.22f));
                    widthMult = thin * (1f + Mathf.Sin(p * Mathf.PI * 10f) * 0.04f);
                }
                else
                {
                    float burst = p < 0.14f ? Mathf.SmoothStep(0.35f, 1.35f, p / 0.14f)
                        : Mathf.Pow(1f - (p - 0.14f) / 0.86f, 1.7f) * 1.35f;
                    widthMult = burst;
                }

                for (int l = 0; l < fx.Layers.Length; l++)
                {
                    var layer = fx.Layers[l];
                    if (layer == null) continue;
                    var bs = fx.BaseScales[l];
                    layer.localScale = new Vector3(bs.x * widthMult, bs.y, bs.z);
                }
            }
        }

        static Mesh BuildLiShuwenUvQuadMesh()
        {
            var m = new Mesh { name = "LiShuwenUvQuad", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Texture2D BuildLiShuwenSoftBeamTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float endFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.10f))
                    * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / 0.10f));
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float a = Mathf.Exp(-dx * dx * 5.2f) * Mathf.Clamp01(1f - dx * dx) * endFade;
                    pixels[y * size + x] = new Color(a, a, a, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildLiShuwenBlastDomeTexture(bool hollowRim)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float halfWidth = Mathf.Lerp(0.10f, 0.96f, Mathf.Pow(v, 0.45f));
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.05f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / 0.16f));
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(((x + 0.5f) / size - 0.5f) * 2f) / Mathf.Max(0.05f, halfWidth);
                    float shape = hollowRim
                        ? (dx < 1f ? Mathf.SmoothStep(1f, 0.72f, dx) : 0f) * Mathf.SmoothStep(0.46f, 0.76f, dx)
                        : (dx < 1f ? Mathf.Pow(1f - dx * dx, 1.15f) : 0f);
                    float a = shape * fade;
                    pixels[y * size + x] = new Color(a, a, a, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildLiShuwenPierceLanceTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                // Sleek FGO afterglow lance (step_129_shot_4/5): crisp pinch at fist (v=0), warm flare at chest (v~0.08), smooth tapering thread!
                float v = (y + 0.5f) / size;
                float fistIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.025f));
                float farOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / 0.12f));
                float chestFlare = Mathf.Exp(-Mathf.Pow((v - 0.08f) / 0.06f, 2f)) * 0.42f;
                float widthProfile = Mathf.Lerp(0.34f, 0.62f, Mathf.Pow(v, 0.5f)) + chestFlare;
                for (int x = 0; x < size; x++)
                {
                    float dx = (((x + 0.5f) / size) - 0.5f) * 2f;
                    float nx = Mathf.Abs(dx) / Mathf.Max(0.10f, widthProfile);
                    float a = Mathf.Clamp01((Mathf.Exp(-nx * nx * 8.5f) * 0.90f + Mathf.Exp(-nx * nx * 2.2f) * 0.38f) * fistIn * farOut);
                    pixels[y * size + x] = new Color(a, a, a, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        static Material CreateLiShuwenSoftBeamMat(Shader shader, Texture2D tex, Color hdrColor)
        {
            var mat = CreateRendAdditiveMat(shader, hdrColor);
            if (mat != null)
            {
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                if (tex != null) mat.SetTexture("_MainTex", tex);
            }
            return mat;
        }

        static bool EnsureLiShuwenGComboFxAssets()
        {
            if (liGQuadMesh != null && liGSoftBeamTex != null && liGBlastDomeTex != null && liGBlastRimTex != null
                && liGPierceLanceTex != null && liGGoldCoreMat != null && liGCrimsonCoreMat != null && liGBackWakeMat != null)
                return true;

            var addShader = ResolveShinParticleShader();
            if (addShader == null) return false;

            if (liGQuadMesh == null) liGQuadMesh = BuildLiShuwenUvQuadMesh();
            if (liGSoftBeamTex == null) liGSoftBeamTex = BuildLiShuwenSoftBeamTexture();
            if (liGBlastDomeTex == null) liGBlastDomeTex = BuildLiShuwenBlastDomeTexture(hollowRim: false);
            if (liGBlastRimTex == null) liGBlastRimTex = BuildLiShuwenBlastDomeTexture(hollowRim: true);
            if (liGPierceLanceTex == null) liGPierceLanceTex = BuildLiShuwenPierceLanceTexture();
            if (liGGoldCoreMat == null)
                liGGoldCoreMat = CreateLiShuwenSoftBeamMat(addShader, liGSoftBeamTex, new Color(3.4f, 2.35f, 0.90f, 1.0f));
            if (liGGoldHaloMat == null)
                liGGoldHaloMat = CreateLiShuwenSoftBeamMat(addShader, liGSoftBeamTex, new Color(2.8f, 0.68f, 0.08f, 0.85f));
            if (liGCrimsonCoreMat == null)
                liGCrimsonCoreMat = CreateLiShuwenSoftBeamMat(addShader, liGPierceLanceTex, new Color(3.6f, 2.85f, 1.95f, 1.0f));
            if (liGCrimsonHaloMat == null)
                liGCrimsonHaloMat = CreateLiShuwenSoftBeamMat(addShader, liGPierceLanceTex, new Color(2.8f, 0.38f, 0.06f, 0.88f));
            if (liGBackWakeMat == null)
                liGBackWakeMat = CreateLiShuwenSoftBeamMat(addShader, liGBlastDomeTex, new Color(1.10f, 0.16f, 0.04f, 0.36f));
            if (liGBlastCoreMat == null)
                liGBlastCoreMat = CreateLiShuwenSoftBeamMat(addShader, liGBlastDomeTex, new Color(3.6f, 3.55f, 3.45f, 1.0f));
            if (liGBlastRimMat == null)
                liGBlastRimMat = CreateLiShuwenSoftBeamMat(addShader, liGBlastRimTex, new Color(3.4f, 0.10f, 0.04f, 0.96f));
            return true;
        }

        static void DisposeSharedLiShuwenGComboAssets()
        {
            DestroyRuntimeObject(ref liGQuadMesh);
            DestroyRuntimeObject(ref liGSoftBeamTex);
            DestroyRuntimeObject(ref liGBlastDomeTex);
            DestroyRuntimeObject(ref liGBlastRimTex);
            DestroyRuntimeObject(ref liGPierceLanceTex);
            DestroyRuntimeObject(ref liGGoldCoreMat);
            DestroyRuntimeObject(ref liGGoldHaloMat);
            DestroyRuntimeObject(ref liGCrimsonCoreMat);
            DestroyRuntimeObject(ref liGCrimsonHaloMat);
            DestroyRuntimeObject(ref liGBackWakeMat);
            DestroyRuntimeObject(ref liGBlastCoreMat);
            DestroyRuntimeObject(ref liGBlastRimMat);
        }
    }
}
