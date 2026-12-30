using System;
using System.IO;
using System.Text;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fbt.Tools
{
    /// <summary>
    /// Compact VisualAuditArena capture tool for Hassan Q (Throwing Dirk):
    /// renders day &amp; night 2x2 closeups and a 15 m gameplay-distance HD peak to verify 3D dirk scale,
    /// orientation, ink contrast, and clean steel/dark-ink trail.
    /// </summary>
    public static class HassanQVisualAudit
    {
        const string HassanFbxPath = "Assets/Art/Heroes/hassan/hassan_s01.fbx";
        const string DummyFbxPath = "Assets/Art/Heroes/okada/okada.fbx";

        [MenuItem("Fbt/VFX/Render Hassan Q Audit")]
        public static void RenderMenu()
        {
            string outDir = Path.Combine(Application.dataPath, "..", "Logs", "HassanQAudit");
            string summary = Render(outDir);
            Debug.Log(summary);
        }

        public static void RenderBatchmode()
        {
            string outDir = Path.Combine(Application.dataPath, "..", "Logs", "HassanQAudit");
            string summary = Render(outDir);
            File.WriteAllText(Path.Combine(outDir, "audit_summary.txt"), summary);
            Debug.Log(summary);
        }

        public static string Render(string outDir)
        {
            Directory.CreateDirectory(outDir);
            VisualAuditArena.EnsureHeroDataLoaded();

            var hassanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HassanFbxPath);
            if (hassanPrefab == null) return $"ERR: Missing {HassanFbxPath}";
            var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyFbxPath) ?? hassanPrefab;

            HassanDirkFx.DisposeSharedAssets();
            HassanDirkFx.PrewarmAssets(hassanPrefab);

            var sb = new StringBuilder();
            sb.AppendLine(HassanDirkFx.DescribeLoadedMesh());
            using (var dayArena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
            {
                CaptureStrip(dayArena, hassanPrefab, dummyPrefab,
                    Path.Combine(outDir, "strip_q_day.png"), cellW: 640, cellH: 420, zoom: 0.48f, sb, "Day");
                CaptureHdGameplay(dayArena, hassanPrefab, dummyPrefab,
                    Path.Combine(outDir, "hd_q_15m.png"), sb);
            }

            using (var nightArena = VisualAuditArena.Create(VisualArenaSurface.DarkAsphalt, nightShare: 1f))
            {
                CaptureStrip(nightArena, hassanPrefab, dummyPrefab,
                    Path.Combine(outDir, "strip_q_night.png"), cellW: 640, cellH: 420, zoom: 0.48f, sb, "Night");
            }

            sb.AppendLine($"Saved Hassan Q audit PNGs to: {outDir}");
            return sb.ToString();
        }

        public static string RenderWallFanPreview(string outPath = null)
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "HassanQAudit");
            Directory.CreateDirectory(dir);
            outPath ??= Path.Combine(dir, "wq_aerial_arc.png");
            VisualAuditArena.EnsureHeroDataLoaded();

            var hassanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HassanFbxPath);
            if (hassanPrefab == null) return $"ERR: Missing {HassanFbxPath}";
            var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyFbxPath) ?? hassanPrefab;
            HassanDirkFx.PrewarmAssets(hassanPrefab);

            const int cw = 640, ch = 420, gap = 2;
            var sheet = new Texture2D(cw * 2 + gap, ch * 2 + gap, TextureFormat.RGB24, false);
            var bg = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(14, 16, 20, 255);
            sheet.SetPixels32(bg);

            try
            {
                using (var arena = VisualAuditArena.Create(VisualArenaSurface.SplitAsphaltAndTile, nightShare: 0f))
                {
                    Vector3 origin = arena.WorldOrigin;
                    arena.AddTestBlock(new Vector3(-5.2f, 2.2f, 0f), new Vector3(1.2f, 4.4f, 6.0f), new Color(0.28f, 0.27f, 0.30f));

                    Vector3 casterPos = origin + new Vector3(-4.2f, 2.40f, 0f);
                    Vector3 targetPos = origin + new Vector3(+3.6f, 0f, 0f);
                    Quaternion casterRot = Quaternion.LookRotation(Vector3.right, Vector3.up) * Quaternion.Euler(-16f, 0f, 0f);
                    Quaternion targetRot = Quaternion.LookRotation(Vector3.left, Vector3.up);

                    var casterGo = Object.Instantiate(hassanPrefab, casterPos, casterRot);
                    var dummyGo = Object.Instantiate(dummyPrefab, targetPos, targetRot);
                    casterGo.hideFlags = HideFlags.HideAndDontSave;
                    dummyGo.hideFlags = HideFlags.HideAndDontSave;
                    SampleClip(casterGo, "dash_end", 0.25f);
                    SampleClip(dummyGo, "idle", 0.1f);

                    float[] fracs = { 0.16f, 0.42f, 0.42f, 0.78f };
                    for (int beat = 0; beat < 4; beat++)
                    {
                        var trails = new HassanDirkFx.TrailController(arena.Camera.transform.parent);
                        try
                        {
                            if (beat == 2)
                                arena.FrameSideView(new Vector3(-0.4f, 0f, 0f), distance: 10.5f, height: 1.85f, fov: 36f);
                            else
                                arena.FrameFuyukiCam(new Vector3(-0.2f, 0f, 0f), zoom: 0.72f, focusHeight: 1.35f);

                            float totalM = 12.5f;
                            float u = fracs[beat];
                            float traveledM = u * totalM;
                            int count = 6;
                            float centerIdx = (count - 1) * 0.5f;
                            Vector3 launchBase = origin + new Vector3(-4.2f, 1.15f, 0f);

                            for (int i = 0; i < count; i++)
                            {
                                byte variant = HassanQ.EncodeWallFanVariant(i, count);
                                HassanQ.TryDecodeAerialVariant(variant, out bool isWall, out float hUnits, out float fanNorm);
                                float yawDeg = (i - centerIdx) * 7.5f;
                                Vector3 bladeDir = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.right;
                                Vector3 pos = launchBase + bladeDir * traveledM;
                                Quaternion rot = Quaternion.LookRotation(bladeDir, Vector3.up);
                                HassanDirkFx.ApplyAerialDirkTrajectory(ref pos, ref rot, isWall, hUnits, fanNorm, traveledM, totalM);
                                trails.UpdateDirkTrail(100 + i, pos, rot, false, traveledM);
                                HassanDirkFx.DrawDirkProjectile(pos, rot, u * 0.46f, vortexBoosted: false, cam: arena.Camera);
                            }
                            trails.Step(1f / 60f, casterPos, casterRot, arena.Camera, visible: true);

                            var rt = RenderTexture.GetTemporary(cw, ch, 24, RenderTextureFormat.ARGB32);
                            var prev = arena.Camera.targetTexture;
                            var prevAct = RenderTexture.active;
                            try
                            {
                                arena.Camera.targetTexture = rt;
                                arena.Camera.Render();
                                RenderTexture.active = rt;
                                var tmp = new Texture2D(cw, ch, TextureFormat.RGB24, false);
                                try
                                {
                                    tmp.ReadPixels(new Rect(0, 0, cw, ch), 0, 0);
                                    tmp.Apply(false);
                                    int col = beat % 2, row = beat / 2;
                                    sheet.SetPixels32(col * (cw + gap), (1 - row) * (ch + gap), cw, ch, tmp.GetPixels32());
                                }
                                finally { Object.DestroyImmediate(tmp); }
                            }
                            finally
                            {
                                arena.Camera.targetTexture = prev;
                                RenderTexture.active = prevAct;
                                RenderTexture.ReleaseTemporary(rt);
                            }
                        }
                        finally { trails.Dispose(); }
                    }
                    Object.DestroyImmediate(casterGo);
                    Object.DestroyImmediate(dummyGo);
                }

                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
            return $"Saved: {outPath}";
        }

        static void CaptureStrip(
            VisualAuditArena arena,
            GameObject hassanPrefab,
            GameObject dummyPrefab,
            string outPath,
            int cellW,
            int cellH,
            float zoom,
            StringBuilder sb,
            string tag)
        {
            const int cols = 2, rows = 2, gap = 2;
            var sheet = new Texture2D(cols * cellW + gap, rows * cellH + gap, TextureFormat.RGB24, false);
            var bg = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(14, 16, 20, 255);
            sheet.SetPixels32(bg);

            try
            {
                for (int beat = 0; beat < 4; beat++)
                {
                    RenderBeat(arena, hassanPrefab, dummyPrefab, beat, zoom, cam =>
                    {
                        var rt = RenderTexture.GetTemporary(cellW, cellH, 24, RenderTextureFormat.ARGB32);
                        var prev = cam.targetTexture;
                        var prevActive = RenderTexture.active;
                        try
                        {
                            cam.targetTexture = rt;
                            cam.Render();
                            RenderTexture.active = rt;
                            var tmp = new Texture2D(cellW, cellH, TextureFormat.RGB24, false);
                            try
                            {
                                tmp.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                                tmp.Apply(false);
                                int col = beat % cols;
                                int row = beat / cols;
                                int px = col * (cellW + gap);
                                int py = (rows - 1 - row) * (cellH + gap);
                                sheet.SetPixels32(px, py, cellW, cellH, tmp.GetPixels32());
                            }
                            finally { Object.DestroyImmediate(tmp); }
                        }
                        finally
                        {
                            cam.targetTexture = prev;
                            RenderTexture.active = prevActive;
                            RenderTexture.ReleaseTemporary(rt);
                        }
                    }, sb, tag);
                }

                sheet.Apply(false);
                File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureHdGameplay(
            VisualAuditArena arena,
            GameObject hassanPrefab,
            GameObject dummyPrefab,
            string outPath,
            StringBuilder sb)
        {
            const int w = VisualAuditArena.DefaultRealHdWidth;
            const int h = VisualAuditArena.DefaultRealHdHeight;
            RenderBeat(arena, hassanPrefab, dummyPrefab, beat: 1, zoom: 0.92f, cam =>
            {
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
                var prev = cam.targetTexture;
                var prevActive = RenderTexture.active;
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    try
                    {
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        tex.Apply(false);
                        File.WriteAllBytes(outPath, tex.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(tex); }
                }
                finally
                {
                    cam.targetTexture = prev;
                    RenderTexture.active = prevActive;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }, sb, "Hd15m");
        }

        static void RenderBeat(
            VisualAuditArena arena,
            GameObject hassanPrefab,
            GameObject dummyPrefab,
            int beat,
            float zoom,
            Action<Camera> capture,
            StringBuilder sb,
            string tag)
        {
            Vector3 origin = arena.WorldOrigin;
            Vector3 casterPos = origin + new Vector3(-3.3f, 0f, 0f);
            Vector3 targetPos = origin + new Vector3(+3.3f, 0f, 0f);
            Quaternion casterRot = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Quaternion targetRot = Quaternion.LookRotation(Vector3.left, Vector3.up);

            var casterGo = Object.Instantiate(hassanPrefab, casterPos, casterRot);
            var dummyGo = Object.Instantiate(dummyPrefab, targetPos, targetRot);
            casterGo.hideFlags = HideFlags.HideAndDontSave;
            dummyGo.hideFlags = HideFlags.HideAndDontSave;

            var trails = new HassanDirkFx.TrailController(arena.Camera.transform.parent);
            try
            {
                SampleClip(casterGo, "atk_q01", beat == 0 ? 0.16f : 0.28f);
                SampleClip(dummyGo, "idle", 0.1f);

                arena.FrameFuyukiCam(new Vector3(0.0f, 0f, 0f), zoom: zoom, focusHeight: 0.9f);

                float h = 1.15f;
                Vector3 dir = Vector3.right;
                Quaternion dirkRot = Quaternion.LookRotation(dir, Vector3.up);

                if (beat == 0)
                {
                    // Throw snap + dirk just launched
                    trails.PlayThrowSnap(casterPos + Vector3.up * h + dir * 0.45f, dir);
                    StepFlight(trails, 1, casterPos + Vector3.up * h + dir * 0.55f, dir, dirkRot, boosted: false, steps: 3, arena.Camera, casterPos, casterRot, out Vector3 curPos);
                    HassanDirkFx.DrawDirkProjectile(curPos, dirkRot, 0.05f, vortexBoosted: false, cam: arena.Camera);
                }
                else if (beat == 1 || beat == 2)
                {
                    // Mid-flight normal (beat 1: ultra-close macro inspection!) vs E Transplant-shotgun LVL 2 (beat 2)
                    bool boosted = beat == 2;
                    int steps = boosted ? 6 : 8;
                    if (beat == 1 && tag != "Hd15m")
                    {
                        float estX = (casterPos.x + 0.55f) + 27.0f * (1f / 60f) * steps - origin.x;
                        arena.FrameFuyukiCam(new Vector3(estX - 0.70f, 0f, 0f), zoom: 0.28f, focusHeight: 1.05f);
                    }
                    StepFlight(trails, beat + 10, casterPos + Vector3.up * h + dir * 0.55f, dir, dirkRot, boosted, steps: steps, arena.Camera, casterPos, casterRot, out Vector3 curPos);
                    HassanDirkFx.DrawDirkProjectile(curPos, dirkRot, 0.12f, vortexBoosted: boosted, cam: arena.Camera);
                    if (tag == "Hd15m")
                    {
                        Vector3 secondPos = curPos - dir * 2.3f + Vector3.forward * 0.45f;
                        trails.UpdateDirkTrail(99, secondPos, dirkRot, false, 1.8f);
                        trails.Step(1f / 60f, casterPos, casterRot, arena.Camera, visible: true);
                        HassanDirkFx.DrawDirkProjectile(secondPos, dirkRot, 0.05f, vortexBoosted: false, cam: arena.Camera);
                    }
                }
                else
                {
                    // Hit impact on dummy
                    StepFlight(trails, 30, casterPos + Vector3.up * h + dir * 2.8f, dir, dirkRot, boosted: false, steps: 5, arena.Camera, casterPos, casterRot, out _);
                    trails.PlayDirkHit(targetPos + Vector3.up * 1.05f - dir * 0.35f, backstab: true);
                    trails.Step(0.032f, casterPos, casterRot, arena.Camera, visible: true);
                }

                capture(arena.Camera);
                sb.AppendLine($"[{tag}] beat={beat} zoom={zoom:F2} trailsIdle={trails.IsIdle}");
            }
            finally
            {
                trails.Dispose();
                Object.DestroyImmediate(casterGo);
                Object.DestroyImmediate(dummyGo);
            }
        }

        static void StepFlight(
            HassanDirkFx.TrailController trails,
            int projId,
            Vector3 startPos,
            Vector3 dir,
            Quaternion rot,
            bool boosted,
            int steps,
            Camera cam,
            Vector3 heroPos,
            Quaternion heroRot,
            out Vector3 endPos)
        {
            const float dt = 1f / 60f;
            float speed = boosted ? 36.4f : 27.0f;
            Vector3 pos = startPos;
            float traveled = 0.25f;
            for (int i = 0; i < steps; i++)
            {
                pos += dir * (speed * dt);
                traveled += speed * dt;
                trails.UpdateDirkTrail(projId, pos, rot, boosted, traveled);
                trails.Step(dt, heroPos, heroRot, cam, visible: i == steps - 1);
            }
            endPos = pos;
        }

        static void SampleClip(GameObject go, string clipName, float timeSec)
        {
            var anim = go.GetComponent<Animation>() ?? go.GetComponentInChildren<Animation>(true);
            if (anim == null || anim[clipName] == null) return;
            var st = anim[clipName];
            st.enabled = true;
            st.weight = 1f;
            st.time = timeSec;
            anim.Sample();
        }
    }
}
