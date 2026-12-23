using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fbt.Tools
{
    /// <summary>
    /// Reusable, zero-scene-mutation Editor HD render harness for auditing
    /// <see cref="TohnoLastArcMovieChoreography"/> inside the real 3D Tohno Mansion Grand Foyer
    /// (<c>ZonesExtra/mansion</c>) with real <see cref="TohnoMansionMovieStage"/> lighting,
    /// <see cref="HeroMotionSmear"/> shader distortion, and live <see cref="VfxPlayer"/> MDX effects.
    /// </summary>
    public static class TohnoMovieAuditTool
    {
        static readonly int FowEnabledId = Shader.PropertyToID("_FbtFowEnabled");
        static readonly int NightShareId = Shader.PropertyToID("_MapNightShare");

        public static string CaptureStep1Audit(string outDir, int width = 768, int height = 512) =>
            CaptureMovieAudit(outDir, TohnoQteOpponent.TohnoLastArcMovie, width, height);

        public static string CaptureMovieAudit(string outDir, TohnoQteOpponent opponent, int width = 768, int height = 512)
        {
            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();

            var mw = Object.FindFirstObjectByType<MapWorld>();
            if (mw == null || mw.ZonesExtra == null)
                return "ERR: MapWorld / ZonesExtra not found in open scene (open Assets/Scenes/Fuyuki.unity).";

            var zExtra = mw.ZonesExtra.gameObject;
            var mansionTr = mw.ZonesExtra.Find(MapWorld.MansionZone);
            if (mansionTr == null)
                return "ERR: ZonesExtra/mansion not found.";

            var unitViews = Object.FindFirstObjectByType<UnitViews>();
            var tohnoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/tohno_shiki/toono_shiki2.fbx");
            var nanayaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/tohno_shiki/qiye1.fbx");
            if (tohnoPrefab == null || nanayaPrefab == null)
                return "ERR: Missing toono_shiki2.fbx or qiye1.fbx.";

            // Save all scene & global states so cleanup leaves zero diff
            bool prevZE = zExtra.activeSelf;
            bool prevM = mansionTr.gameObject.activeSelf;
            float prevFow = Shader.GetGlobalFloat(FowEnabledId);
            float prevNight = Shader.GetGlobalFloat(NightShareId);
            var prevMainCam = Camera.main;
            string prevMainTag = prevMainCam != null ? prevMainCam.tag : null;
            var savedMansionLights = new List<(Light l, float orig)>();
            var hiddenSunRends = new List<Renderer>();

            GameObject camGo = null;
            GameObject vfxGo = null;
            VfxPlayer vfxPlayer = null;
            TohnoQteDirectorView director = null;
            TohnoQteActor tohnoActor = null;
            TohnoQteActor nanayaActor = null;
            TohnoQteActor decoyActor = null;

            const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            TohnoLastArcMovieChoreography choreo = null;
            MethodInfo vfxStepInternal = null;
            MethodInfo vfxClearAll = null;

            try
            {
                // Purge any stale temporary afterimage/ghost/stage GameObjects left from previous EditMode runs
                foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (go != null && !EditorUtility.IsPersistent(go)
                        && (go.name == "TohnoMansionMovieStage"
                            || (go.hideFlags == HideFlags.DontSave
                                && (go.name.IndexOf("Afterimage", StringComparison.OrdinalIgnoreCase) >= 0
                                    || go.name.IndexOf("Ghost", StringComparison.OrdinalIgnoreCase) >= 0
                                    || go.name.IndexOf("qiye1(Clone)", StringComparison.OrdinalIgnoreCase) >= 0))))
                        Object.DestroyImmediate(go);
                }

                zExtra.SetActive(true);
                mansionTr.gameObject.SetActive(true);
                Shader.SetGlobalFloat(FowEnabledId, 0f);
                Shader.SetGlobalFloat(NightShareId, 0.92f);

                // Match MapWorld.SetMansionVoidMode(true) identically for daytime sun/fire patches & baked point lights
                foreach (var r in mansionTr.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null && r.enabled && (r.gameObject.name == "m_mansion_sun_patch" || r.gameObject.name == "m_mansion_fire_ember"))
                    {
                        r.enabled = false;
                        hiddenSunRends.Add(r);
                    }
                }
                foreach (var l in mansionTr.GetComponentsInChildren<Light>(true))
                {
                    if (l != null)
                    {
                        savedMansionLights.Add((l, l.intensity));
                        l.intensity *= 0.10f;
                    }
                }

                if (prevMainCam != null) prevMainCam.tag = "Untagged";

                camGo = new GameObject("TohnoMovieAuditCam") { hideFlags = HideFlags.HideAndDontSave };
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.012f, 0.018f, 0.044f, 1f);
                cam.useOcclusionCulling = false;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = TohnoQteDirectorView.FarClipMindscape;

                vfxGo = new GameObject("_TohnoMovieAuditVfx") { hideFlags = HideFlags.HideAndDontSave };
                vfxPlayer = vfxGo.AddComponent<VfxPlayer>();
                typeof(VfxPlayer).GetMethod("EnsureInitialized", Priv)?.Invoke(vfxPlayer, null);
                vfxStepInternal = typeof(VfxPlayer).GetMethod("StepInternal", Priv);
                vfxClearAll = typeof(VfxPlayer).GetMethod("ClearAll", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

                // Build live TohnoQteDirectorView + actors + TohnoLastArcMovieChoreography directly!
                director = new TohnoQteDirectorView();
                var dirType = typeof(TohnoQteDirectorView);
                tohnoActor = TohnoQteActor.Spawn(tohnoPrefab, "AuditTohno", TohnoQteRigKind.Tohno, paused: false);
                nanayaActor = TohnoQteActor.Spawn(nanayaPrefab, "AuditNanaya", TohnoQteRigKind.Nanaya, paused: false);
                decoyActor = TohnoQteActor.Spawn(nanayaPrefab, "AuditDecoy", TohnoQteRigKind.Nanaya, paused: false);
                tohnoActor.StageOrigin = TohnoMansionMovieStage.StageOrigin;
                nanayaActor.StageOrigin = TohnoMansionMovieStage.StageOrigin;
                decoyActor.StageOrigin = TohnoMansionMovieStage.StageOrigin;
                decoyActor.SetAlpha(0f);

                dirType.GetField("tohnoActor", Priv)?.SetValue(director, tohnoActor);
                dirType.GetField("enemyActor", Priv)?.SetValue(director, nanayaActor);
                dirType.GetField("decoyActor", Priv)?.SetValue(director, decoyActor);
                dirType.GetField("activeStageOrigin", Priv)?.SetValue(director, TohnoMansionMovieStage.StageOrigin);
                dirType.GetField("active", Priv)?.SetValue(director, true);

                choreo = (TohnoLastArcMovieChoreography)dirType.GetField("lastArcMovie", Priv)?.GetValue(director);
                var stepActiveFx = dirType.GetMethod("StepActiveFx", Priv);

                float movieDur = TohnoQteTrial.GetIntroDuration(opponent);
                var trial = new TohnoQteTrial();
                var trialType = typeof(TohnoQteTrial);
                void SetTrialProp(string name, object val) => trialType.GetProperty(name, Priv)?.SetValue(trial, val);
                SetTrialProp("Active", true);
                SetTrialProp("Opponent", opponent);
                SetTrialProp("Phase", TohnoQtePhase.Intro);
                SetTrialProp("PhaseElapsed", 0f);
                SetTrialProp("PhaseDuration", movieDur);

                choreo.OnEnterPhase(director, unitViews, -1, null, TohnoQtePhase.Intro, Color.cyan);

                // Warm up URP shader variants on newly activated Mansion meshes before capturing Frame 1
                var warmFc = choreo.Step(director, unitViews, -1, null, trial, 0f, inHitStop: false, phaseChanged: true);
                choreo.SyncMansionLighting(0f, warmFc.Position, warmFc.LookTarget, warmFc.RimSuppress, warmFc.StudioKeyBoost);
                ApplyCam(cam, warmFc.Position, warmFc.LookTarget, warmFc.Fov, warmFc.RollDeg);
                var warmRt = new RenderTexture(64, 64, 16, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
                try { cam.targetTexture = warmRt; cam.Render(); cam.targetTexture = null; }
                finally { Object.DestroyImmediate(warmRt); }
                choreo.OnEnterPhase(director, unitViews, -1, null, TohnoQtePhase.Intro, Color.cyan);

                var captures = opponent == TohnoQteOpponent.TohnoInterceptMovie
                    ? new (float t, string file, int closeupTarget)[]
                    {
                        (3.26f, "m2_01_bullet_suspense.png", 0),
                        (3.56f, "m2_02_whip_launch_img1.png", 0),
                        (3.80f, "m2_03_whirl_tornado_img2.png", 2),
                        (3.94f, "m2_04_catch_impact_frame.png", 0),
                        (4.14f, "m2_05_catch_slowmo_hold.png", 0),
                        (4.62f, "m2_06_caught_reveal.png", 0),
                        (5.06f, "m2_07_trueg_slash1.png", 0),
                        (5.62f, "m2_08_trueg_slash2_impact.png", 0),
                        (6.50f, "m2_09_trueg_cut3_moon.png", 0),
                        (6.98f, "m2_10a_trueg_plunge_impact.png", 0),
                        (7.14f, "m2_10b_trueg_shatter_slowmo.png", 0),
                        (8.12f, "m2_11a_alt_turn.png", 0),
                        (8.92f, "m2_11b_alt_pose.png", 0),
                        (9.55f, "m2_11c_eclipse_mid.png", 0),
                        (10.55f, "m2_12_moonlight_solo.png", 0),
                        (11.35f, "m2_13a_fade_mid.png", 0),
                        (11.94f, "m2_13b_fade_black.png", 0),
                    }
                    : new (float t, string file, int closeupTarget)[]
                    {
                        (0.32f, "s0_01_standoff.png", 0),
                        (1.04f, "s0_02_opener_g.png", 0),
                        (1.44f, "s0_03a_windup_early.png", 0),
                        (1.60f, "s0_03b_windup_mid.png", 0),
                        (1.69f, "s0_03c_windup_tip.png", 0),
                        (1.80f, "s0_04_throw_smear_img2.png", 1),
                        (1.94f, "s0_05_flash_vanish.png", 0),
                        (2.48f, "s0_06_knife_flight.png", 0),
                        (2.89f, "m1_01a_heart_pierce.png", 0),
                        (2.97f, "m1_01b_vault_dive.png", 0),
                        (3.12f, "m1_01c_vault_whipup.png", 0),
                        (3.55f, "m1_01e_pre_snap.png", 0),
                        (3.60f, "m1_02a_neck_impact.png", 0),
                        (3.76f, "m1_02b_neck_blood.png", 0),
                        (4.14f, "m1_03a_backflip_apex.png", 0),
                        (4.30f, "m1_03b_backflip_drop.png", 0),
                        (4.37f, "m1_03c_pre_touch.png", 0),
                        (4.41f, "m1_03d_foot_contact.png", 0),
                        (4.46f, "m1_03e_knee_squash.png", 0),
                        (4.56f, "m1_03f_kneel_settled.png", 0),
                        (4.63f, "m1_04_land_kneel_ghost.png", 0),
                        (6.40f, "m1_05_eclipse_mid_kneel.png", 0),
                        (7.90f, "m1_07_moonlight_kneel_solo.png", 0),
                        (9.00f, "m1_08a_fade_mid.png", 0),
                        (9.68f, "m1_08b_fade_black.png", 0),
                    };

                const float dt = 1f / 60f;
                int capIdx = 0;
                float simT = 0f;
                float totalDur = movieDur + TohnoQteTrial.PureMovieOutroDuration;
                bool enteredOutro = false;
                bool first = true;

                while (capIdx < captures.Length && simT <= totalDur + 0.05f)
                {
                    bool inOutro = simT >= movieDur;
                    bool phaseJustChanged = first || (inOutro && !enteredOutro);
                    if (inOutro && !enteredOutro)
                    {
                        enteredOutro = true;
                        SetTrialProp("Phase", TohnoQtePhase.OutroWin);
                        SetTrialProp("PhaseDuration", TohnoQteTrial.PureMovieOutroDuration);
                    }
                    SetTrialProp("PhaseElapsed", inOutro ? simT - movieDur : simT);
                    SetTrialProp("TotalElapsed", simT);
                    tohnoActor.StepPoseBlend(dt);
                    nanayaActor.StepPoseBlend(dt);
                    decoyActor.StepPoseBlend(dt);
                    var fc = choreo.Step(director, unitViews, -1, null, trial, dt, inHitStop: false, phaseChanged: phaseJustChanged);
                    first = false;
                    tohnoActor.ApplyHeadGear(director.GlassesOffActive, director.AllowMorphGlassesProp);

                    float vfxScale = fc.VfxTimeScale > 0.001f ? fc.VfxTimeScale : 1f;
                    stepActiveFx?.Invoke(director, new object[] { dt, vfxScale, false });
                    choreo.SyncExtraVfxClocks(vfxScale);
                    // Exact 60 Hz deterministic VfxPlayer step (100% Play Mode parity instead of Editor Time.deltaTime!)
                    vfxStepInternal?.Invoke(vfxPlayer, new object[] { dt });

                    choreo.SyncMansionLighting(dt, fc.Position, fc.LookTarget, fc.RimSuppress, fc.StudioKeyBoost);
                    choreo.ApplyStandaloneScreenFx();

                    if (simT + 0.001f >= captures[capIdx].t)
                    {
                        var item = captures[capIdx];
                        ApplyCam(cam, fc.Position, fc.LookTarget, fc.Fov, fc.RollDeg);
                        string p = Path.Combine(outDir, item.file);
                        RenderCameraToPng(cam, p, width, height);
                        sb.AppendLine($"Captured {item.file} @ t={simT:F2}s | hasVfx={VfxPlayer.HasActiveEffects} | nSmear={nanayaActor.UsingSmear} | tSmear={tohnoActor.UsingSmear} | glassesOff={director.GlassesOffActive}");

                        if (item.closeupTarget != 0)
                        {
                            var focusActor = item.closeupTarget == 2 ? tohnoActor : nanayaActor;
                            Vector3 chestL = focusActor.VisualChestWorld - TohnoMansionMovieStage.StageOrigin;
                            bool aerial = chestL.y > 1.75f;
                            Vector3 focus = aerial
                                ? TohnoMansionMovieStage.StageOrigin + new Vector3(chestL.x - 0.08f, 1.62f, 0f)
                                : focusActor.WorldPos + new Vector3(item.closeupTarget == 2 ? -0.14f : 0.18f, 1.04f, 0f);
                            Vector3 sideCamPos = focus + new Vector3(0f, 0.04f, aerial ? -3.15f : -2.85f);
                            ApplyCam(cam, sideCamPos, focus, 38f, 0f);
                            string sideFile = item.file.Replace(".png", "_closeup.png");
                            RenderCameraToPng(cam, Path.Combine(outDir, sideFile), width, height);
                            sb.AppendLine($"Captured {sideFile} @ t={simT:F2}s");
                        }
                        capIdx++;
                    }
                    simT += dt;
                }
            }
            finally
            {
                choreo?.ClearStandaloneScreenFx();
                director?.Reset(destroyImmediate: true);
                tohnoActor?.Dispose(true);
                nanayaActor?.Dispose(true);
                decoyActor?.Dispose(true);
                vfxClearAll?.Invoke(null, null);
                if (vfxGo != null) Object.DestroyImmediate(vfxGo);
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (prevMainCam != null) prevMainCam.tag = string.IsNullOrEmpty(prevMainTag) ? "MainCamera" : prevMainTag;
                foreach (var r in hiddenSunRends) if (r != null) r.enabled = true;
                foreach (var (l, orig) in savedMansionLights) if (l != null) l.intensity = orig;
                Shader.SetGlobalFloat(FowEnabledId, prevFow);
                Shader.SetGlobalFloat(NightShareId, prevNight);
                mansionTr.gameObject.SetActive(prevM);
                zExtra.SetActive(prevZE);
            }

            return sb.ToString();
        }

        static void ApplyCam(Camera cam, Vector3 pos, Vector3 look, float fov, float rollDeg)
        {
            cam.fieldOfView = fov;
            cam.transform.position = pos;
            Vector3 fwd = look - pos;
            if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
            cam.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up) * Quaternion.AngleAxis(rollDeg, Vector3.forward);
        }

        static void RenderCameraToPng(Camera cam, string path, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply(false);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prevActive;
                cam.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
