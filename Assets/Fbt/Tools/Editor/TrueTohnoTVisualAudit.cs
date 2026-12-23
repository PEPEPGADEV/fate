using System;
using System.IO;
using System.Reflection;
using System.Text;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Tools
{
    /// <summary>
    /// Reusable EditMode HD visual audit harness for <see cref="TrueTohnoT"/> (<c>true_tohno_t</c>)
    /// on <see cref="VisualAuditArena"/> using Fuyuki's REAL live gameplay camera (<c>FOV 60°</c>,
    /// <c>offset (0, 14, -9) * 0.82</c>, <c>pitch 55°</c>, <c>16:9 960x540</c>) with real URP HDR + Bloom enabled.
    /// Captures individual 16:9 HD frames for every beat, a 4-direction compass sheet (E/N/W/S),
    /// and a 0.25x slow-motion verification sheet.
    /// </summary>
    public static class TrueTohnoTVisualAudit
    {
        const string ShikiPrefabPath = "Assets/Art/Heroes/tohno_shiki/toono_shiki2.fbx";
        const string SatsujinkiPrefabPath = "Assets/Art/Heroes/tohno_shiki/tohno_saju.fbx";
        const string VictimPrefabPath = "Assets/Art/Heroes/bruno/bruno.fbx";

        const float FuyukiFovDeg = 60f;
        const float FuyukiPitchDeg = 55f;
        const float FuyukiDefaultZoom = 0.82f;
        const int HdW = 960;
        const int HdH = 540;
        static readonly Vector3 FuyukiBaseOffset = new Vector3(0f, 14f, -9f);

        public static string CaptureFullAudit(string outDir, bool satsujinki = false)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            string fbxPath = satsujinki ? SatsujinkiPrefabPath : ShikiPrefabPath;
            var shikiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (shikiPrefab == null) return $"ERR: Prefab not found at {fbxPath}";
            var victimPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VictimPrefabPath) ?? shikiPrefab;

            var sb = new StringBuilder();
            using (var arena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
            {
                ConfigureRealFuyukiCamera(arena.Camera);

                // 1. Capture all 13 individual 16:9 HD frames (960x540) at 1x speed on real Fuyuki 60-deg camera
                CaptureFullRunHd(arena, shikiPrefab, fbxPath, victimPrefab, satsujinki, outDir, new Vec2(1f, 0f), timeScale: 1f, sb);

                // 2. Capture 4-direction compass check (E, N, W, S) for ZigZag + Blood Eruption
                CaptureFourDirsSheet(arena, shikiPrefab, fbxPath, victimPrefab, satsujinki, Path.Combine(outDir, "t_4dirs_compass.png"), sb);

                // 3. Capture 0.25x slow-mo verification sheet (ZigZag, Coil, FinalLunge, Blood Eruption)
                CaptureSlowMoSheet(arena, shikiPrefab, fbxPath, victimPrefab, satsujinki, Path.Combine(outDir, "t_slowmo_025x.png"), sb);
            }

            return sb.ToString();
        }

        static void ConfigureRealFuyukiCamera(Camera cam)
        {
            if (cam == null) return;
            cam.fieldOfView = FuyukiFovDeg;
            cam.allowHDR = true;
            var urpType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpType == null) return;
            var data = cam.GetComponent(urpType) ?? cam.gameObject.AddComponent(urpType);
            if (data == null) return;
            var ppProp = urpType.GetProperty("renderPostProcessing", BindingFlags.Instance | BindingFlags.Public);
            ppProp?.SetValue(data, true);
        }

        static void FrameRealFuyukiCam(VisualAuditArena arena, Vector3 focusWorld, float zoom = FuyukiDefaultZoom)
        {
            arena.Camera.fieldOfView = FuyukiFovDeg;
            arena.Camera.transform.position = focusWorld + FuyukiBaseOffset * zoom;
            arena.Camera.transform.rotation = Quaternion.Euler(FuyukiPitchDeg, 0f, 0f);
        }

        static void CaptureRealHdPng(Camera cam, RenderTexture rt, Texture2D tex, string outPath)
        {
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prevActive;
            cam.targetTexture = prevTarget;
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
        }

        static GameObject InstantiateHero(GameObject prefab, string fbxPath, Vector3 pos, Quaternion rot)
        {
            var go = Object.Instantiate(prefab, pos, rot);
            go.hideFlags = HideFlags.HideAndDontSave;
            var anim = go.GetComponent<Animation>() ?? go.AddComponent<Animation>();
            AnimationClip firstIdle = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && anim[clip.name] == null)
                {
                    anim.AddClip(clip, clip.name);
                    if (firstIdle == null && (clip.name == "stand" || clip.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0))
                        firstIdle = clip;
                }
            }
            if (firstIdle != null)
            {
                anim[firstIdle.name].wrapMode = WrapMode.Loop;
                anim.Play(firstIdle.name, PlayMode.StopAll);
                anim.Sample();
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;
            return go;
        }

        static void ApplyBlindfoldState(GameObject shikiGo, bool satsujinki, bool forcesOff, string activeClip = null)
        {
            if (!satsujinki || shikiGo == null) return;
            foreach (var r in shikiGo.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.name == "Geoset_2")
                {
                    if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
                    r.enabled = true;
                }
                else if (r.name == "Geoset_3")
                {
                    bool dualKnives = activeClip == "attack_2";
                    if (dualKnives && !r.gameObject.activeSelf) r.gameObject.SetActive(true);
                    r.enabled = dualKnives;
                }
                else if (r.name == "Geoset_5")
                {
                    r.enabled = !forcesOff;
                }
            }
        }

        static void CaptureFullRunHd(
            VisualAuditArena arena,
            GameObject shikiPrefab,
            string shikiFbxPath,
            GameObject victimPrefab,
            bool satsujinki,
            string outDir,
            Vec2 dir,
            float timeScale,
            StringBuilder sb)
        {
            const BindingFlags anyInst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            var uvGo = new GameObject("_TrueTohnoTAuditUv") { hideFlags = HideFlags.HideAndDontSave };
            var shikiGo = InstantiateHero(shikiPrefab, shikiFbxPath, arena.WorldOrigin, Quaternion.identity);
            var victimGo = InstantiateHero(victimPrefab, victimPrefab == shikiPrefab ? shikiFbxPath : VictimPrefabPath, arena.WorldOrigin, Quaternion.identity);
            var rt = new RenderTexture(HdW, HdH, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var tex = new Texture2D(HdW, HdH, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var uv = uvGo.AddComponent<UnitViews>();
                var stepGhosts = typeof(UnitViews).GetMethod("StepIkkiAfterimages", anyInst);
                var clearGhosts = typeof(UnitViews).GetMethod("ClearIkkiAfterimages", anyInst);

                var tViewType = typeof(UnitViews).Assembly.GetType("Fbt.View.TrueTohnoTView");
                var entryType = typeof(UnitViews).GetNestedType("Entry", BindingFlags.NonPublic | BindingFlags.Public);
                var tView = Activator.CreateInstance(tViewType);
                var mStep = tViewType.GetMethod("Step", anyInst);
                var mCue = tViewType.GetMethod("OnAbilityCue", anyInst);
                var mReset = tViewType.GetMethod("Reset", anyInst);
                var pForcesOff = tViewType.GetProperty("ForcesGlassesOff", anyInst);

                var shikiAnim = shikiGo.GetComponent<Animation>();
                var entry = Activator.CreateInstance(entryType);
                entryType.GetField("Transform").SetValue(entry, shikiGo.transform);
                entryType.GetField("Animation").SetValue(entry, shikiAnim);
                entryType.GetField("ModelPrefab").SetValue(entry, shikiPrefab);

                var sim = new Simulation();
                var cStart = arena.SimAt(-dir.X * 180f, -dir.Y * 180f);
                var tStart = arena.SimAt(dir.X * 180f, dir.Y * 180f);
                var caster = sim.Spawn(0, cStart, 2000f, 340f, Loadouts.TohnoShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.TohnoShiki);
                caster.TimeScale = timeScale;
                typeof(TohnoShikiD).GetProperty("Evolution").SetValue(
                    TohnoShikiD.Of(caster),
                    satsujinki ? TohnoEvolution.Satsujinki : TohnoEvolution.TrueTohno);

                var tAb = TrueTohnoT.Of(caster);
                int tIdx = -1;
                for (int i = 0; i < caster.Abilities.Count; i++)
                    if (caster.Abilities[i] == tAb) { tIdx = i; break; }

                shikiGo.transform.position = arena.ToArenaWorld(caster.Position);
                shikiGo.transform.rotation = Quaternion.LookRotation(new Vector3(dir.X, 0f, dir.Y), Vector3.up);
                victimGo.transform.position = arena.ToArenaWorld(target.Position);
                victimGo.transform.rotation = Quaternion.LookRotation(new Vector3(-dir.X, 0f, -dir.Y), Vector3.up);
                FrameRealFuyukiCam(arena, arena.WorldOrigin);

                sim.Apply(caster, Order.Cast(tIdx, tStart));
                foreach (var ev in sim.Events)
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == caster.Id && ev.AbilityIndex == tIdx)
                        mCue.Invoke(tView, new object[] { uv, entry, sim, caster, ev, true, false });

                bool[] cap = new bool[13];
                int impactTick = -1;
                int launchTick = -1;
                float dt = 1f / 60f;
                int maxTicks = Mathf.RoundToInt(250f / Mathf.Max(0.2f, timeScale));

                for (int tick = 0; tick < maxTicks; tick++)
                {
                    sim.Step();
                    long tk = sim.Tick;
                    shikiGo.transform.position = arena.ToArenaWorld(caster.Position, sim.UnitHeight(caster));
                    if (caster.Facing.LengthSquared() > 1e-4f)
                        shikiGo.transform.rotation = Quaternion.LookRotation(new Vector3(caster.Facing.X, 0f, caster.Facing.Y), Vector3.up);
                    victimGo.transform.position = arena.ToArenaWorld(target.Position, sim.UnitHeight(target));

                    foreach (var ev in sim.Events)
                    {
                        if (ev.Tick == tk && ev.Kind == SimEventKind.AbilityCue && ev.UnitId == caster.Id && ev.AbilityIndex == tIdx)
                        {
                            mCue.Invoke(tView, new object[] { uv, entry, sim, caster, ev, true, false });
                            if (ev.SecondaryId == TrueTohnoT.CueFinalImpact) impactTick = tick;
                            if (ev.SecondaryId == TrueTohnoT.CueFinalLaunch) launchTick = tick;
                        }
                    }

                    float unitDt = dt * caster.TimeScale;
                    mStep.Invoke(tView, new object[] { uv, entry, 0, sim, caster, false, unitDt });
                    string curClip = (string)entryType.GetField("Clip").GetValue(entry);
                    ApplyBlindfoldState(shikiGo, satsujinki, pForcesOff != null && (bool)pForcesOff.GetValue(tView), curClip);
                    float baseRate = (float)entryType.GetField("ActionBaseRate").GetValue(entry);
                    if (!string.IsNullOrEmpty(curClip) && shikiAnim[curClip] != null)
                    {
                        var st = shikiAnim[curClip];
                        st.time = Mathf.Clamp(st.time + unitDt * baseRate, 0f, Mathf.Max(0f, st.length - 0.001f));
                        shikiAnim.Play(curClip, PlayMode.StopAll);
                        st.weight = 1f; st.enabled = true; shikiAnim.Sample();
                    }
                    stepGhosts?.Invoke(uv, new object[] { false, unitDt });

                    var cpWorld = shikiGo.transform.position;
                    var vpWorld = victimGo.transform.position;
                    var midWorld = (cpWorld + vpWorld) * 0.5f;

                    if (!cap[0] && tick == 5)
                    {
                        cap[0] = true;
                        FrameRealFuyukiCam(arena, cpWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_01_startup.png"));
                    }
                    if (!cap[1] && caster.Dash != null && tick >= 17)
                    {
                        cap[1] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_02_approach.png"));
                    }
                    if (!cap[2] && tAb.Phase == TrueTohnoTPhase.ZigZag && tAb.SlashesDone == 1 && tAb.Timer >= 0.04f)
                    {
                        cap[2] = true;
                        FrameRealFuyukiCam(arena, vpWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_03_zigzag_hit1.png"));
                    }
                    if (!cap[3] && tAb.Phase == TrueTohnoTPhase.ZigZag && tAb.SlashesDone == 3 && tAb.Timer >= 0.06f)
                    {
                        cap[3] = true;
                        FrameRealFuyukiCam(arena, vpWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_04_zigzag_hit3.png"));
                    }
                    if (!cap[4] && tAb.Phase == TrueTohnoTPhase.DeathLineCoil && tAb.Timer >= 0.28f)
                    {
                        cap[4] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_05_coil.png"));
                    }
                    if (!cap[5] && tAb.Phase == TrueTohnoTPhase.FinalLunge && tAb.Timer >= 0.09f)
                    {
                        cap[5] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_06_final_lunge.png"));
                    }
                    if (!cap[6] && impactTick >= 0 && (tick - impactTick) * unitDt >= 0.03f)
                    {
                        cap[6] = true;
                        FrameRealFuyukiCam(arena, vpWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_07_hit7_x_wave_a.png"));
                    }
                    if (!cap[7] && impactTick >= 0 && (tick - impactTick) * unitDt >= 0.08f)
                    {
                        cap[7] = true;
                        FrameRealFuyukiCam(arena, vpWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_08_hit7_x_blood_onset.png"));
                    }
                    if (!cap[8] && impactTick >= 0 && (tick - impactTick) * unitDt >= 0.13f)
                    {
                        cap[8] = true;
                        FrameRealFuyukiCam(arena, vpWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_09_hit7_blood_climax.png"));
                    }
                    float launchDur = Mathf.Max(0.20f, tAb.LaunchDuration);
                    if (!cap[9] && launchTick >= 0 && (tick - launchTick) * unitDt >= launchDur * 0.14f)
                    {
                        cap[9] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_10_hit7_blood_fade.png"));
                    }
                    if (!cap[11] && launchTick >= 0 && (tick - launchTick) * unitDt >= launchDur * 0.45f)
                    {
                        cap[11] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_10b_launch_air.png"));
                    }
                    if (!cap[12] && launchTick >= 0 && (tick - launchTick) * unitDt >= launchDur * 0.78f)
                    {
                        cap[12] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_10c_launch_late.png"));
                    }
                    if (!cap[10] && launchTick >= 0 && (tick - launchTick) * unitDt >= launchDur + 0.02f)
                    {
                        cap[10] = true;
                        FrameRealFuyukiCam(arena, midWorld);
                        CaptureRealHdPng(arena.Camera, rt, tex, Path.Combine(outDir, "t_11_launch_landing.png"));
                    }
                }

                mReset.Invoke(tView, new object[] { true });
                clearGhosts?.Invoke(uv, null);

                int count = 0;
                for (int i = 0; i < cap.Length; i++) if (cap[i]) count++;
                sb.AppendLine($"Real-cam 16:9 HD 1x frames captured: {count}/{cap.Length} (FOV={FuyukiFovDeg}, zoom={FuyukiDefaultZoom:0.00})");
            }
            finally
            {
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(shikiGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        static void CaptureFourDirsSheet(VisualAuditArena arena, GameObject shikiPrefab, string shikiFbxPath, GameObject victimPrefab, bool satsujinki, string outPath, StringBuilder sb)
        {
            const int cellW = 480, cellH = 270;
            Vec2[] dirs = { new Vec2(1f, 0f), new Vec2(0f, 1f), new Vec2(-1f, 0f), new Vec2(0f, -1f) };
            var sheet = new Texture2D(cellW * 4, cellH * 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                for (int d = 0; d < 4; d++)
                {
                    CaptureTwoBeatsToSheet(arena, shikiPrefab, shikiFbxPath, victimPrefab, satsujinki, dirs[d], timeScale: 1f, sheet, col: d, cellW, cellH,
                        beat0: TrueTohnoTPhase.ZigZag, beat1: TrueTohnoTPhase.FinalImpactHold);
                }
                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
                sb.AppendLine($"4-direction compass sheet saved: {outPath}");
            }
            finally { Object.DestroyImmediate(sheet); }
        }

        static void CaptureSlowMoSheet(VisualAuditArena arena, GameObject shikiPrefab, string shikiFbxPath, GameObject victimPrefab, bool satsujinki, string outPath, StringBuilder sb)
        {
            const int cellW = 480, cellH = 270;
            var sheet = new Texture2D(cellW * 2, cellH * 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                CaptureTwoBeatsToSheet(arena, shikiPrefab, shikiFbxPath, victimPrefab, satsujinki, new Vec2(1f, 0f), timeScale: 0.25f, sheet, col: 0, cellW, cellH,
                    beat0: TrueTohnoTPhase.ZigZag, beat1: TrueTohnoTPhase.DeathLineCoil);
                CaptureTwoBeatsToSheet(arena, shikiPrefab, shikiFbxPath, victimPrefab, satsujinki, new Vec2(1f, 0f), timeScale: 0.25f, sheet, col: 1, cellW, cellH,
                    beat0: TrueTohnoTPhase.FinalLunge, beat1: TrueTohnoTPhase.FinalImpactHold);
                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
                sb.AppendLine($"0.25x slow-mo sheet saved: {outPath}");
            }
            finally { Object.DestroyImmediate(sheet); }
        }

        static void CaptureTwoBeatsToSheet(
            VisualAuditArena arena,
            GameObject shikiPrefab,
            string shikiFbxPath,
            GameObject victimPrefab,
            bool satsujinki,
            Vec2 dir,
            float timeScale,
            Texture2D sheet,
            int col,
            int cellW,
            int cellH,
            TrueTohnoTPhase beat0,
            TrueTohnoTPhase beat1)
        {
            const BindingFlags anyInst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            var uvGo = new GameObject("_TrueTohnoTSubUv") { hideFlags = HideFlags.HideAndDontSave };
            var shikiGo = InstantiateHero(shikiPrefab, shikiFbxPath, arena.WorldOrigin, Quaternion.identity);
            var victimGo = InstantiateHero(victimPrefab, victimPrefab == shikiPrefab ? shikiFbxPath : VictimPrefabPath, arena.WorldOrigin, Quaternion.identity);
            var rt = new RenderTexture(cellW, cellH, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            var cellTex = new Texture2D(cellW, cellH, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            var prevTarget = arena.Camera.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                var uv = uvGo.AddComponent<UnitViews>();
                var stepGhosts = typeof(UnitViews).GetMethod("StepIkkiAfterimages", anyInst);
                var clearGhosts = typeof(UnitViews).GetMethod("ClearIkkiAfterimages", anyInst);
                var tViewType = typeof(UnitViews).Assembly.GetType("Fbt.View.TrueTohnoTView");
                var entryType = typeof(UnitViews).GetNestedType("Entry", BindingFlags.NonPublic | BindingFlags.Public);
                var tView = Activator.CreateInstance(tViewType);
                var mStep = tViewType.GetMethod("Step", anyInst);
                var mCue = tViewType.GetMethod("OnAbilityCue", anyInst);
                var mReset = tViewType.GetMethod("Reset", anyInst);
                var pForcesOff = tViewType.GetProperty("ForcesGlassesOff", anyInst);

                var shikiAnim = shikiGo.GetComponent<Animation>();
                var entry = Activator.CreateInstance(entryType);
                entryType.GetField("Transform").SetValue(entry, shikiGo.transform);
                entryType.GetField("Animation").SetValue(entry, shikiAnim);
                entryType.GetField("ModelPrefab").SetValue(entry, shikiPrefab);

                var sim = new Simulation();
                var cStart = arena.SimAt(-dir.X * 180f, -dir.Y * 180f);
                var tStart = arena.SimAt(dir.X * 180f, dir.Y * 180f);
                var caster = sim.Spawn(0, cStart, 2000f, 340f, Loadouts.TohnoShiki);
                var target = sim.Spawn(1, tStart, 50000f, 340f, Loadouts.TohnoShiki);
                caster.TimeScale = timeScale;
                typeof(TohnoShikiD).GetProperty("Evolution").SetValue(
                    TohnoShikiD.Of(caster),
                    satsujinki ? TohnoEvolution.Satsujinki : TohnoEvolution.TrueTohno);
                var tAb = TrueTohnoT.Of(caster);
                int tIdx = -1;
                for (int i = 0; i < caster.Abilities.Count; i++)
                    if (caster.Abilities[i] == tAb) { tIdx = i; break; }

                shikiGo.transform.position = arena.ToArenaWorld(caster.Position);
                victimGo.transform.position = arena.ToArenaWorld(target.Position);
                FrameRealFuyukiCam(arena, arena.WorldOrigin);
                sim.Apply(caster, Order.Cast(tIdx, tStart));

                bool got0 = false, got1 = false;
                float dt = 1f / 60f;
                int maxTicks = Mathf.RoundToInt(220f / Mathf.Max(0.2f, timeScale));

                void BlitCell(int row, Vector3 focusWorld)
                {
                    FrameRealFuyukiCam(arena, focusWorld);
                    arena.Camera.targetTexture = rt;
                    arena.Camera.Render();
                    RenderTexture.active = rt;
                    cellTex.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                    cellTex.Apply(false);
                    RenderTexture.active = null;
                    arena.Camera.targetTexture = prevTarget;
                    sheet.SetPixels(col * cellW, row * cellH, cellW, cellH, cellTex.GetPixels());
                }

                for (int tick = 0; tick < maxTicks && !(got0 && got1); tick++)
                {
                    sim.Step();
                    long tk = sim.Tick;
                    shikiGo.transform.position = arena.ToArenaWorld(caster.Position, sim.UnitHeight(caster));
                    if (caster.Facing.LengthSquared() > 1e-4f)
                        shikiGo.transform.rotation = Quaternion.LookRotation(new Vector3(caster.Facing.X, 0f, caster.Facing.Y), Vector3.up);
                    victimGo.transform.position = arena.ToArenaWorld(target.Position, sim.UnitHeight(target));

                    foreach (var ev in sim.Events)
                        if (ev.Tick == tk && ev.Kind == SimEventKind.AbilityCue && ev.UnitId == caster.Id && ev.AbilityIndex == tIdx)
                            mCue.Invoke(tView, new object[] { uv, entry, sim, caster, ev, true, false });

                    float unitDt = dt * caster.TimeScale;
                    mStep.Invoke(tView, new object[] { uv, entry, 0, sim, caster, false, unitDt });
                    string curClip = (string)entryType.GetField("Clip").GetValue(entry);
                    ApplyBlindfoldState(shikiGo, satsujinki, pForcesOff != null && (bool)pForcesOff.GetValue(tView), curClip);
                    float baseRate = (float)entryType.GetField("ActionBaseRate").GetValue(entry);
                    if (!string.IsNullOrEmpty(curClip) && shikiAnim[curClip] != null)
                    {
                        var st = shikiAnim[curClip];
                        st.time = Mathf.Clamp(st.time + unitDt * baseRate, 0f, Mathf.Max(0f, st.length - 0.001f));
                        shikiAnim.Play(curClip, PlayMode.StopAll);
                        st.weight = 1f; st.enabled = true; shikiAnim.Sample();
                    }
                    stepGhosts?.Invoke(uv, new object[] { false, unitDt });

                    var vpWorld = victimGo.transform.position;
                    var midWorld = (shikiGo.transform.position + victimGo.transform.position) * 0.5f;

                    if (!got0 && MatchesBeat(tAb, beat0)) { got0 = true; BlitCell(row: 1, focusWorld: beat0 == TrueTohnoTPhase.DeathLineCoil ? midWorld : vpWorld); }
                    if (!got1 && MatchesBeat(tAb, beat1)) { got1 = true; BlitCell(row: 0, focusWorld: beat1 == TrueTohnoTPhase.DeathLineCoil ? midWorld : vpWorld); }
                }

                mReset.Invoke(tView, new object[] { true });
                clearGhosts?.Invoke(uv, null);
            }
            finally
            {
                RenderTexture.active = prevActive;
                arena.Camera.targetTexture = prevTarget;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(cellTex);
                Object.DestroyImmediate(shikiGo);
                Object.DestroyImmediate(victimGo);
                Object.DestroyImmediate(uvGo);
            }
        }

        static bool MatchesBeat(TrueTohnoT tAb, TrueTohnoTPhase beat)
        {
            switch (beat)
            {
                case TrueTohnoTPhase.ZigZag: return tAb.Phase == TrueTohnoTPhase.ZigZag && tAb.SlashesDone == 3 && tAb.Timer >= 0.06f;
                case TrueTohnoTPhase.DeathLineCoil: return tAb.Phase == TrueTohnoTPhase.DeathLineCoil && tAb.Timer >= 0.28f;
                case TrueTohnoTPhase.FinalLunge: return tAb.Phase == TrueTohnoTPhase.FinalLunge && tAb.Timer >= 0.09f;
                case TrueTohnoTPhase.FinalImpactHold: return tAb.Phase == TrueTohnoTPhase.FinalImpactHold && tAb.Timer >= Mathf.Min(0.05f, tAb.ImpactHoldDuration * 0.75f);
                default: return false;
            }
        }
    }
}
