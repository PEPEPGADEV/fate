using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fbt.Tools
{
    /// <summary>
    /// Captures two high-clarity Fuyuki contact sheets (W coin/trail focus + full Q/E/D/F/R/T/G kit)
    /// under the real 55-deg MOBA camera + close-ups so Kira's custom shaders, coin relief, curved ribbons,
    /// 3D bubbles, and ASBR flipbooks can be inspected directly on sunlit Fuyuki ground.
    /// </summary>
    public static class KiraVfxPreview
    {
        const string KiraFbx = "Assets/Art/Heroes/kira/kira.fbx";
        const string StandFbx = "Assets/Art/Heroes/kira/kira_stand.fbx";
        const string ShaFbx = "Assets/Art/Heroes/kira/sheer_heart_attack.fbx";
        const string DummyFbx = "Assets/Art/Heroes/lei_heng/lei_heng.fbx";

        static readonly int NightShareId = Shader.PropertyToID("_MapNightShare");
        static readonly int FowEnabledId = Shader.PropertyToID("_FbtFowEnabled");

        sealed class RigPuppet : IDisposable
        {
            public readonly GameObject Root;
            readonly AnimationClip[] clips;
            readonly List<(SkinnedMeshRenderer src, Mesh baked, Transform proxy)> parts = new List<(SkinnedMeshRenderer, Mesh, Transform)>();

            public RigPuppet(string assetPath)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null) return;
                Root = Object.Instantiate(prefab);
                HideRecursive(Root);
                clips = AnimationUtility.GetAnimationClips(prefab);
                foreach (var smr in Root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (!smr.enabled) continue;
                    smr.enabled = false;
                    var go = new GameObject(smr.name + "_Baked") { hideFlags = HideFlags.HideAndDontSave };
                    var m = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    parts.Add((smr, m, go.transform));
                }
            }

            public void Pose(string clipName, float frac, Vector3 pos, Quaternion rot, bool visible = true)
            {
                if (Root == null) return;
                Root.transform.SetPositionAndRotation(pos, rot);
                AnimationClip chosen = null;
                if (clips != null)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i] != null && clips[i].name == clipName) { chosen = clips[i]; break; }
                    }
                    if (chosen == null && clips.Length > 0) chosen = clips[0];
                }
                if (chosen != null) chosen.SampleAnimation(Root, Mathf.Clamp01(frac) * chosen.length);
                foreach (var (src, baked, proxy) in parts)
                {
                    proxy.gameObject.SetActive(visible);
                    if (!visible) continue;
                    src.BakeMesh(baked, false);
                    proxy.SetPositionAndRotation(src.transform.position, src.transform.rotation);
                }
            }

            static void HideRecursive(GameObject go)
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            public void Dispose()
            {
                foreach (var (_, baked, proxy) in parts)
                {
                    if (proxy != null) Object.DestroyImmediate(proxy.gameObject);
                    if (baked != null) Object.DestroyImmediate(baked);
                }
                parts.Clear();
                if (Root != null) Object.DestroyImmediate(Root);
            }
        }

        static CaptureSession active;

        [MenuItem("Fbt/VFX/Capture Kira Contact Sheets")]
        public static void CaptureDefault() => CaptureToDirectory("Temp/KiraVfxPreview");

        public static string CaptureToDirectory(string outDir)
        {
            active?.Dispose();
            Directory.CreateDirectory(outDir);
            active = new CaptureSession(outDir, rSequenceOnly: false);
            EditorApplication.update += StepCapture;
            return Path.GetFullPath(outDir);
        }

        public static string CaptureRSequence(string outDir)
        {
            active?.Dispose();
            Directory.CreateDirectory(outDir);
            active = new CaptureSession(outDir, rSequenceOnly: true);
            EditorApplication.update += StepCapture;
            return Path.GetFullPath(outDir);
        }

        static void StepCapture()
        {
            if (active == null)
            {
                EditorApplication.update -= StepCapture;
                return;
            }
            try
            {
                if (active.StepOneFrame())
                {
                    string summary = active.Summary;
                    active.Dispose();
                    active = null;
                    EditorApplication.update -= StepCapture;
                    Debug.Log("KiraVfxPreview DONE: " + summary);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                active?.Dispose();
                active = null;
                EditorApplication.update -= StepCapture;
            }
        }

        sealed class CaptureSession : IDisposable
        {
            const int TileW = 340;
            const int TileH = 260;

            readonly string outDir;
            readonly bool rSequenceOnly;
            readonly Camera cam;
            readonly RenderTexture rt;
            readonly Texture2D tileTex;
            readonly Texture2D sheetW;
            readonly Texture2D sheetKit;
            readonly RigPuppet kira;
            readonly RigPuppet stand;
            readonly RigPuppet sha;
            readonly RigPuppet dummy;
            readonly KiraRibbonSystem ribbons;
            readonly KiraExplosionVfx explosions;
            readonly Vector3 spot;
            readonly float prevNight;
            readonly float prevFow;
            readonly Light sunLight;
            readonly float prevSunIntensity;
            readonly Color prevSunColor;
            int stepIndex;
            int waitFrames;

            public string Summary { get; private set; }

            public CaptureSession(string outDir, bool rSequenceOnly = false)
            {
                this.outDir = outDir;
                this.rSequenceOnly = rSequenceOnly;
                prevNight = Shader.GetGlobalFloat(NightShareId);
                prevFow = Shader.GetGlobalFloat(FowEnabledId);
                Shader.SetGlobalFloat(FowEnabledId, 0f);

                var mapWorld = Object.FindFirstObjectByType<MapWorld>();
                if (mapWorld != null)
                    typeof(MapWorld).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(mapWorld, null);

                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional && l.enabled)
                    {
                        sunLight = l;
                        prevSunIntensity = l.intensity;
                        prevSunColor = l.color;
                        break;
                    }
                }

                // Wide open sunlit concrete plaza on Fuyuki (aiming left/-X stays 100% clear of all buildings!).
                float gy = WorldScale.GroundY(-14.6f, 2.5f);
                spot = new Vector3(-14.6f, gy, 2.5f);

                var camGo = new GameObject("KiraVfxPreviewCam") { hideFlags = HideFlags.HideAndDontSave };
                cam = camGo.AddComponent<Camera>();
                cam.CopyFrom(Camera.main != null ? Camera.main : SceneView.lastActiveSceneView?.camera);
                cam.fieldOfView = 50f;
                cam.enabled = false;
                cam.allowHDR = true;

                rt = new RenderTexture(TileW, TileH, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
                tileTex = new Texture2D(TileW, TileH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                sheetW = new Texture2D(TileW * 3, TileH * 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                sheetKit = new Texture2D(TileW * 4, TileH * 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };

                kira = new RigPuppet(KiraFbx);
                stand = new RigPuppet(StandFbx);
                sha = new RigPuppet(ShaFbx);
                dummy = new RigPuppet(DummyFbx);
                ribbons = new KiraRibbonSystem();
                explosions = new KiraExplosionVfx();

                KiraWorldVfx.EnsureSharedAssets();
                KiraExplosionVfx.EnsureSharedAssets();
            }

            // Wait 1 idle frame between tiles so Unity clears Graphics.DrawMesh dynamic queue completely.
            public bool StepOneFrame()
            {
                if (waitFrames > 0)
                {
                    waitFrames--;
                    return false;
                }

                int totalTiles = rSequenceOnly ? 6 : 14; // 6 for R sequence OR 6 for Sheet W + 8 for Sheet Kit
                if (stepIndex >= totalTiles)
                {
                    if (rSequenceOnly)
                    {
                        string pathR = Path.Combine(outDir, "kira_r_sequence.png");
                        File.WriteAllBytes(pathR, sheetW.EncodeToPNG());
                        Summary = pathR;
                    }
                    else
                    {
                        string pathW = Path.Combine(outDir, "kira_w_showcase.png");
                        string pathKit = Path.Combine(outDir, "kira_kit_showcase.png");
                        File.WriteAllBytes(pathW, sheetW.EncodeToPNG());
                        File.WriteAllBytes(pathKit, sheetKit.EncodeToPNG());
                        Summary = $"{pathW} | {pathKit}";
                    }
                    return true;
                }

                RenderTile(stepIndex);
                stepIndex++;
                waitFrames = 1;
                return false;
            }

            void PlaceMobaCam(Vector3 focus, float distScale = 0.72f)
            {
                Vector3 off = new Vector3(0f, 14f, -9f) * distScale;
                cam.transform.position = focus + off;
                cam.transform.rotation = Quaternion.LookRotation(focus - cam.transform.position, Vector3.up);
                cam.fieldOfView = 48f;
            }

            void HideAllPuppets()
            {
                kira.Pose("stand", 0f, spot, Quaternion.identity, false);
                stand.Pose("stand", 0f, spot, Quaternion.identity, false);
                sha.Pose("stand", 0f, spot, Quaternion.identity, false);
                dummy.Pose("stand", 0f, spot, Quaternion.identity, false);
            }

            void RenderTile(int idx)
            {
                ribbons.Clear();
                explosions.Clear();
                KiraWorldVfx.StepLights(10f);
                HideAllPuppets();
                Shader.SetGlobalFloat(NightShareId, 0f);
                KiraWorldVfx.SetPreviewCameraOverride(cam);

                if (rSequenceOnly)
                    DrawRSequenceTile(idx);
                else if (idx < 6)
                    DrawWTile(idx);
                else
                    DrawKitTile(idx - 6);

                if (!rSequenceOnly && idx == 5 && sunLight != null)
                {
                    sunLight.intensity = prevSunIntensity * 0.22f;
                    sunLight.color = new Color(0.42f, 0.50f, 0.78f);
                }

                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;

                if (!rSequenceOnly && idx == 5 && sunLight != null)
                {
                    sunLight.intensity = prevSunIntensity;
                    sunLight.color = prevSunColor;
                }

                var prevRt = RenderTexture.active;
                RenderTexture.active = rt;
                tileTex.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
                tileTex.Apply(false, false);
                RenderTexture.active = prevRt;

                KiraWorldVfx.SetPreviewCameraOverride(null);
                KiraWorldVfx.StepLights(10f);
                Shader.SetGlobalFloat(NightShareId, prevNight);
                Shader.SetGlobalFloat(FowEnabledId, prevFow);
                if (sunLight != null)
                {
                    sunLight.intensity = prevSunIntensity;
                    sunLight.color = prevSunColor;
                }

                if (idx < 6)
                {
                    int col = idx % 3;
                    int row = 1 - (idx / 3);
                    CopyTile(tileTex, sheetW, col * TileW, row * TileH);
                }
                else
                {
                    int k = idx - 6;
                    int col = k % 4;
                    int row = 1 - (k / 4);
                    CopyTile(tileTex, sheetKit, col * TileW, row * TileH);
                }
            }

            void DrawRSequenceTile(int stage)
            {
                Vector3 fwd = Vector3.left;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 camBack = KiraWorldVfx.CameraRotation * Vector3.back;
                Vector3 kiraPos = spot - fwd * 1.9f;
                Quaternion rotFwd = Quaternion.LookRotation(fwd, Vector3.up);
                Quaternion rotBack = Quaternion.LookRotation(-fwd, Vector3.up);
                Quaternion ringRot = rotFwd * Quaternion.Euler(90f, 0f, 0f);

                switch (stage)
                {
                    case 0:
                    {
                        // 0: Rush Dash — Killer Queen lunges out with rose-magenta Stand ribbon
                        PlaceMobaCam(spot + fwd * 0.6f, 0.68f);
                        kira.Pose("barrage_start", 0.55f, kiraPos, rotFwd, true);
                        Vector3 stPos = spot - fwd * 0.2f;
                        stand.Pose("dash", 0.35f, stPos, rotFwd * Quaternion.Euler(16f, 0f, 0f), true);
                        dummy.Pose("stand", 0.2f, spot + fwd * 1.6f, rotBack, true);
                        for (int i = 0; i <= 10; i++)
                        {
                            float u = i / 10f;
                            Vector3 p = Vector3.Lerp(kiraPos + fwd * 0.4f, stPos, u) + Vector3.up * 1.05f;
                            ribbons.PushPoint(600, p, KiraRibbonStyle.StandMagenta, 0.48f, 0.24f, Color.white, 0.88f, 1.46f, 0.06f);
                        }
                        ribbons.Draw(0.4f, cam);
                        KiraWorldVfx.DrawGlint(stPos + Vector3.up * 1.05f + fwd * 0.44f, 0.66f, KiraWorldVfx.HdrBrightGold, 80f, 0.55f, KiraWorldVfx.InkPlum);
                        break;
                    }
                    case 1:
                    {
                        // 1: Barrage Punch 2 — tight spa_04_lp contact + fist shock rings + camera-offset hit flash
                        PlaceMobaCam(spot + fwd * 1.2f, 0.64f);
                        camBack = KiraWorldVfx.CameraRotation * Vector3.back;
                        Vector3 vicPos = spot + fwd * 1.65f;
                        Vector3 stPos = vicPos - fwd * 0.78f;
                        kira.Pose("barrage_loop", 0.35f, kiraPos, rotFwd, true);
                        stand.Pose("spa_04_lp", 0.25f, stPos, rotFwd * Quaternion.Euler(8f, 0f, 0f), true);
                        dummy.Pose("hurt", 0.36f, vicPos, rotBack * Quaternion.Euler(-15f, 0f, 9f), true);
                        Vector3 hit = vicPos + Vector3.up * 1.04f;
                        KiraWorldVfx.DrawVectorRail(vicPos + Vector3.up * 0.065f, vicPos + fwd * 3.2f + Vector3.up * 0.065f, 0.42f, 0.5f, 0.42f, new Color(1.95f, 1.38f, 0.28f, 0.52f), KiraWorldVfx.HdrMagenta);
                        for (int p = 0; p < 5; p++)
                        {
                            float oy = ((p % 3) - 1) * 0.19f;
                            float ox = ((p & 1) == 0 ? -0.22f : 0.22f);
                            Vector3 s = stPos + Vector3.up * (1.02f + oy) + right * ox;
                            Vector3 t = hit + Vector3.up * (oy * 0.4f) + right * (ox * 0.4f) + fwd * 0.42f;
                            KiraWorldVfx.DrawStreak(t, s, p == 0 ? 0.26f : 0.16f, (p & 1) == 0 ? KiraWorldVfx.HdrMagenta : KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum, 0.72f);
                        }
                        KiraWorldVfx.DrawShockRing3D(hit + fwd * 0.12f, ringRot, 0.36f, 0.78f, 1.2f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum);
                        KiraWorldVfx.DrawImpact(hit + fwd * 0.25f + camBack * 0.20f, 0.95f, 0.22f, KiraWorldVfx.HdrMagenta, 28f, KiraWorldVfx.InkPlum, 0.70f);
                        explosions.SpawnStandSlash(hit + fwd * 0.15f, fwd, 1.72f, 0.18f, -34f, goldTint: false);
                        explosions.StepAndDraw(0.05f, false);
                        ribbons.EmitBurstSparks(hit + fwd * 0.2f, fwd * 1.2f + Vector3.up * 0.2f, 10, 4.4f, 9.6f, 0.70f, 0.09f, 0.38f, 0.16f, 0.26f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, 5.0f);
                        ribbons.StepAndDraw(0.05f, 0.4f, cam);
                        break;
                    }
                    case 2:
                    {
                        // 2: Barrage Punch 8 — victim + Stand physically driven +1.4m forward with wake ribbon!
                        PlaceMobaCam(spot + fwd * 2.2f, 0.66f);
                        camBack = KiraWorldVfx.CameraRotation * Vector3.back;
                        Vector3 vicPos = spot + fwd * 2.95f;
                        Vector3 stPos = vicPos - fwd * 0.76f;
                        kira.Pose("barrage_loop", 0.65f, kiraPos, rotFwd, true);
                        stand.Pose("spa_04_lp", 0.65f, stPos, rotFwd * Quaternion.Euler(8f, 0f, 0f), true);
                        dummy.Pose("hurt", 0.42f, vicPos, rotBack * Quaternion.Euler(-19f, 0f, -10f), true);
                        Vector3 hit = vicPos + Vector3.up * 1.04f;
                        for (int i = 0; i <= 10; i++)
                        {
                            Vector3 wp = Vector3.Lerp(spot + fwd * 1.55f, vicPos, i / 10f) + Vector3.up * 0.20f;
                            ribbons.PushPoint(601, wp, KiraRibbonStyle.StandMagenta, 0.28f, 0.24f, new Color(1f, 0.86f, 0.96f, 0.76f), 0.76f, 1.24f, 0.05f);
                        }
                        KiraWorldVfx.DrawVectorRail(vicPos + Vector3.up * 0.065f, vicPos + fwd * 3.2f + Vector3.up * 0.065f, 0.46f, 1.2f, 0.65f, new Color(1.95f, 1.38f, 0.28f, 0.62f), KiraWorldVfx.HdrMagenta);
                        for (int p = 0; p < 6; p++)
                        {
                            float oy = ((p % 3) - 1) * 0.20f;
                            float ox = ((p & 1) == 0 ? -0.24f : 0.24f);
                            Vector3 s = stPos + Vector3.up * (1.02f + oy) + right * ox;
                            Vector3 t = hit + Vector3.up * (oy * 0.4f) + right * (ox * 0.4f) + fwd * 0.44f;
                            KiraWorldVfx.DrawStreak(t, s, p == 0 ? 0.26f : 0.16f, (p & 1) == 0 ? KiraWorldVfx.HdrBrightGold : KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, 0.72f);
                        }
                        KiraWorldVfx.DrawShockRing3D(hit + fwd * 0.14f, ringRot, 0.42f, 0.78f, 2.2f, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum);
                        KiraWorldVfx.DrawImpact(hit + fwd * 0.25f + camBack * 0.20f, 1.15f, 0.20f, KiraWorldVfx.HdrBrightGold, -42f, KiraWorldVfx.InkPlum, 0.70f);
                        explosions.SpawnStandSlash(hit + fwd * 0.16f, fwd, 2.00f, 0.18f, 36f, goldTint: true);
                        explosions.StepAndDraw(0.05f, false);
                        ribbons.EmitBurstSparks(hit + fwd * 0.22f, fwd * 1.25f + Vector3.up * 0.22f, 12, 4.4f, 10.2f, 0.68f, 0.095f, 0.40f, 0.16f, 0.28f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, 5.0f);
                        ribbons.StepAndDraw(0.05f, 0.8f, cam);
                        break;
                    }
                    case 3:
                    {
                        // 3: Finisher Windup (0.22 s) — Killer Queen coils barrage_end with blazing palm charge!
                        PlaceMobaCam(spot + fwd * 2.6f, 0.66f);
                        Vector3 vicPos = spot + fwd * 3.35f;
                        Vector3 stPos = vicPos - fwd * 0.68f;
                        kira.Pose("barrage_end", 0.30f, kiraPos, rotFwd, true);
                        stand.Pose("barrage_end", 0.32f, stPos, rotFwd * Quaternion.Euler(10f, 0f, 0f), true);
                        dummy.Pose("hurt", 0.45f, vicPos, rotBack * Quaternion.Euler(-16f, 0f, 0f), true);
                        Vector3 palmPos = stPos + fwd * 0.32f + Vector3.up * 1.06f;
                        KiraWorldVfx.DrawVectorRail(vicPos + Vector3.up * 0.065f, vicPos + fwd * 3.2f + Vector3.up * 0.065f, 0.56f, 1.9f, 1.0f, new Color(1.80f, 0.18f, 0.22f, 0.84f), KiraWorldVfx.HdrMagenta);
                        KiraWorldVfx.DrawGlint(palmPos, 1.38f, KiraWorldVfx.HdrCrimson, 120f, 0.60f, KiraWorldVfx.InkCrimson);
                        KiraWorldVfx.DrawShockRing3D(palmPos, ringRot, 0.48f, 0.72f, 3.0f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum);
                        ribbons.EmitBurstSparks(palmPos, fwd * 0.6f + Vector3.up * 0.4f, 12, 2.8f, 6.8f, 0.95f, 0.09f, 0.32f, 0.16f, 0.28f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, 2.5f);
                        ribbons.StepAndDraw(0.06f, 1.0f, cam);
                        break;
                    }
                    case 4:
                    {
                        // 4: Explosive Palm Finisher Peak (t=0.14 s) — barrage_end 55% impact + Heavy 3.95m grounded 3D explosion!
                        PlaceMobaCam(spot + fwd * 3.2f, 0.74f);
                        camBack = KiraWorldVfx.CameraRotation * Vector3.back;
                        Vector3 vicStart = spot + fwd * 3.35f;
                        Vector3 stPos = vicStart - fwd * 0.48f;
                        kira.Pose("barrage_end", 0.60f, kiraPos, rotFwd, true);
                        stand.Pose("barrage_end", 0.56f, stPos, rotFwd * Quaternion.Euler(18f, 0f, 0f), true);
                        dummy.Pose("knockback", 0.35f, vicStart + fwd * 1.25f + Vector3.up * 0.85f, rotBack, true);
                        Vector3 blastCenter = vicStart + Vector3.up * 1.06f + fwd * 0.48f;
                        explosions.SpawnExplosion(blastCenter, 3.35f, KiraBlastTier.Heavy, directionalDir: fwd, grounded: true, durationScale: 0.96f);
                        explosions.SpawnStandSlash(blastCenter, fwd, 2.65f, 0.24f, -18f, goldTint: true);
                        explosions.StepAndDraw(0.14f, false);
                        KiraWorldVfx.DrawShockRing3D(blastCenter + fwd * 0.75f, ringRot, 1.85f, 0.74f, 1.6f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum);
                        KiraWorldVfx.DrawSkullSigil(blastCenter + camBack * 0.42f, KiraWorldVfx.CameraRotation, 1.10f, new Color(1f, 0.88f, 0.50f, 0.92f));
                        ribbons.EmitBurstSparks(blastCenter, fwd * 1.05f + Vector3.up * 0.35f, 24, 5.2f, 13.8f, 0.64f, 0.12f, 0.56f, 0.24f, 0.46f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, 7.5f);
                        ribbons.StepAndDraw(0.08f, 1.2f, cam);
                        break;
                    }
                    case 5:
                    {
                        // 5: Post-Blast Roiling Smoke & Scorch Crater (t=0.38 s) — victim launched +3.2m straight along fwd!
                        PlaceMobaCam(spot + fwd * 3.6f, 0.76f);
                        Vector3 vicStart = spot + fwd * 3.35f;
                        Vector3 stPos = vicStart - fwd * 0.52f;
                        kira.Pose("barrage_end", 0.88f, kiraPos, rotFwd, true);
                        stand.Pose("barrage_end", 0.86f, stPos, rotFwd * Quaternion.Euler(12f, 0f, 0f), true);
                        dummy.Pose("knockback", 0.75f, vicStart + fwd * 3.05f + Vector3.up * 0.28f, rotBack, true);
                        Vector3 blastCenter = vicStart + Vector3.up * 1.06f + fwd * 0.48f;
                        explosions.SpawnExplosion(blastCenter, 3.35f, KiraBlastTier.Heavy, directionalDir: fwd, grounded: true, durationScale: 0.96f);
                        explosions.StepAndDraw(0.38f, false);
                        break;
                    }
                }
            }

            void DrawWTile(int wIdx)
            {
                Vector3 fwd = Vector3.left;
                switch (wIdx)
                {
                    case 0:
                    {
                        // Tile W0: Macro Close-up of 3D Embossed Gold Coin (Airborne Pure Gold, Angled Milled Edge, Armed Alert)
                        Vector3 c = spot + Vector3.up * 1.1f;
                        cam.transform.position = c + new Vector3(0f, 0.85f, -1.75f);
                        cam.transform.rotation = Quaternion.LookRotation(c - cam.transform.position, Vector3.up);
                        cam.fieldOfView = 38f;
                        KiraWorldVfx.DrawCoin(c + new Vector3(-0.62f, 0f, 0f), Quaternion.Euler(-58f, 15f, 0f), 0.62f, charge: 0.14f, flash: 0.12f, phase: 0.5f);
                        KiraWorldVfx.DrawCoin(c + new Vector3(0.00f, 0.08f, 0f), Quaternion.Euler(14f, 35f, 68f), 0.62f, charge: 0.20f, flash: 0.45f, phase: 1.2f);
                        KiraWorldVfx.DrawCoin(c + new Vector3(0.62f, 0f, 0f), Quaternion.Euler(-54f, -18f, 0f), 0.62f, charge: 1.55f, flash: 0.25f, phase: 2.0f, chargeColor: KiraWorldVfx.HdrCrimson);
                        KiraWorldVfx.DrawGlint(c + new Vector3(0.18f, 0.28f, -0.18f), 0.44f, KiraWorldVfx.HdrBrightGold, roll: 22f, cover: 0.45f, contrast: KiraWorldVfx.InkBronze);
                        break;
                    }
                    case 1:
                    {
                        // Tile W1: Toss Release & Early Parabolic Arc (Kira in coin_toss pose)
                        PlaceMobaCam(spot + fwd * 2.2f, 0.58f);
                        kira.Pose("coin_toss", 0.60f, spot, Quaternion.LookRotation(fwd, Vector3.up), true);
                        Vector3 hand = spot + fwd * 0.55f + Vector3.up * 1.38f;
                        KiraWorldVfx.DrawGlint(hand, 0.78f, KiraWorldVfx.HdrBrightGold, roll: 25f, cover: 0.50f, contrast: KiraWorldVfx.InkBronze);
                        KiraWorldVfx.DrawShockRing3D(hand + fwd * 0.18f, Quaternion.LookRotation(fwd) * Quaternion.Euler(90f, 0f, 0f), 0.44f, 0.88f, 0.4f, KiraWorldVfx.HdrGold, KiraWorldVfx.InkBronze);
                        SimulateCoinArc(spot, fwd, 6.0f, endP: 0.52f, ricochet: false, clock: 0.40f);
                        break;
                    }
                    case 2:
                    {
                        // Tile W2: Full Juicy Parabolic Mid-Air Arc under 55-deg MOBA Camera
                        PlaceMobaCam(spot + fwd * 3.2f, 0.70f);
                        kira.Pose("coin_toss", 0.90f, spot, Quaternion.LookRotation(fwd, Vector3.up), true);
                        SimulateCoinArc(spot, fwd, 7.6f, endP: 0.78f, ricochet: false, clock: 0.85f);
                        break;
                    }
                    case 3:
                    {
                        // Tile W3: Wall Ricochet V-Bend + Spark Shower + Impact Starburst
                        PlaceMobaCam(spot + fwd * 2.4f + Vector3.forward * 1.2f, 0.65f);
                        kira.Pose("stand", 0.2f, spot - fwd * 1.0f, Quaternion.LookRotation(fwd, Vector3.up), true);
                        Vector3 wallPt = spot + fwd * 3.4f;
                        Vector3 bounceDir = new Vector3(0.62f, 0f, 0.78f).normalized;
                        SimulateCoinRicochet(spot - fwd * 0.6f, wallPt, bounceDir, 4.2f, clock: 1.35f);
                        break;
                    }
                    case 4:
                    {
                        // Tile W4: Landed Coins (Arming + Armed + Alerted)
                        PlaceMobaCam(spot + fwd * 1.0f, 0.56f);
                        kira.Pose("stand", 0.1f, spot - fwd * 2.2f, Quaternion.LookRotation(fwd), true);
                        DrawLandedCoinDemo(spot + fwd * -0.4f + new Vector3(0f, 0f, 0.2f), armed: false, alerted: false, phase: 0.4f);
                        DrawLandedCoinDemo(spot + fwd * 1.3f + new Vector3(0f, 0f, 0.1f), armed: true, alerted: false, phase: 1.4f);
                        DrawLandedCoinDemo(spot + fwd * 3.1f + new Vector3(0f, 0f, -0.2f), armed: true, alerted: true, phase: 2.2f);
                        break;
                    }
                    case 5:
                    {
                        // Tile W5: Nighttime W Arc + Landed Coin Contrast Check
                        Shader.SetGlobalFloat(NightShareId, 1f);
                        PlaceMobaCam(spot + fwd * 3.0f, 0.68f);
                        kira.Pose("coin_toss", 0.75f, spot, Quaternion.LookRotation(fwd, Vector3.up), true);
                        SimulateCoinArc(spot, fwd, 7.2f, endP: 0.72f, ricochet: false, clock: 1.1f);
                        DrawLandedCoinDemo(spot + fwd * 2.8f + Vector3.forward * 1.8f, armed: true, alerted: false, phase: 1.8f);
                        break;
                    }
                }
            }

            void SimulateCoinArc(Vector3 origin, Vector3 dir, float totalM, float endP, bool ricochet, float clock)
            {
                const int steps = 24;
                Vector3 lastPos = origin;
                for (int i = 0; i <= steps; i++)
                {
                    float p = Mathf.Lerp(0.05f, endP, i / (float)steps);
                    float apex = Mathf.Clamp(0.68f + totalM * 0.10f, 0.78f, 1.55f);
                    float y = Mathf.Lerp(1.34f, 0.18f, p) + Mathf.Sin(p * Mathf.PI) * apex;
                    Vector3 g = origin + dir * (p * totalM);
                    Vector3 pt = g + Vector3.up * y;
                    ribbons.PushPoint(100, pt - dir * 0.10f, KiraRibbonStyle.GoldCoin, 0.25f, 0.46f, Color.white, 0.88f, 1.20f, 0.05f, emitCoinMotes: true);
                    ribbons.StepOnly(0.010f);
                    lastPos = pt;
                }
                ribbons.Draw(clock, cam);
                Vector3 gHead = new Vector3(lastPos.x, spot.y, lastPos.z);
                KiraWorldVfx.DrawGroundShadow(gHead, 0.30f, 0.36f);
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(46f, 24f, 32f);
                KiraWorldVfx.DrawCoin(lastPos, rot, 0.66f, charge: 0.14f, flash: 0.45f, phase: clock);
                Vector3 camRight = cam.transform.right;
                KiraWorldVfx.DrawGlint(lastPos + camRight * 0.24f + Vector3.up * 0.19f, 0.42f, KiraWorldVfx.HdrBrightGold, roll: 24f, cover: 0.40f, contrast: KiraWorldVfx.InkBronze);
            }

            void SimulateCoinRicochet(Vector3 start, Vector3 wallPt, Vector3 bounceDir, float afterLen, float clock)
            {
                Vector3 inDir = (wallPt - start).normalized;
                float inDist = Vector3.Distance(start, wallPt);
                for (int i = 0; i <= 14; i++)
                {
                    float p = i / 14f;
                    float y = Mathf.Lerp(1.32f, 0.46f, p) + Mathf.Sin(p * Mathf.PI) * 0.72f;
                    ribbons.PushPoint(101, start + inDir * (p * inDist) + Vector3.up * y, KiraRibbonStyle.GoldCoin, 0.25f, 0.46f, Color.white, 0.88f, 1.20f, 0.05f, true);
                    ribbons.StepOnly(0.009f);
                }
                Vector3 corner = wallPt + Vector3.up * 0.46f;
                ribbons.StampCorner(101, corner, 1.50f);
                ribbons.EmitBurstSparks(corner, Vector3.up * 0.5f + bounceDir * 0.5f, 16, 2.5f, 6.5f, 0.9f, 0.095f, 0.34f, 0.22f, 0.38f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrGold, KiraWorldVfx.InkBronze, 5.5f);

                Vector3 head = corner;
                for (int i = 1; i <= 12; i++)
                {
                    float p = (i / 12f) * 0.68f;
                    float y = Mathf.Lerp(0.46f, 0.18f, p) + Mathf.Sin(p * Mathf.PI) * 0.72f;
                    head = wallPt + bounceDir * (p * afterLen) + Vector3.up * y;
                    ribbons.PushPoint(101, head - bounceDir * 0.10f, KiraRibbonStyle.GoldCoin, 0.28f, 0.46f, Color.white, 0.88f, 1.28f, 0.05f, true);
                    ribbons.StepOnly(0.009f);
                }
                ribbons.Draw(clock, cam);
                KiraWorldVfx.DrawImpact(corner, 1.35f, 0.26f, KiraWorldVfx.HdrBrightGold, roll: 18f, contrast: KiraWorldVfx.InkBronze, cover: 0.58f);
                KiraWorldVfx.DrawGroundRing(wallPt + Vector3.up * 0.045f, 0.78f, 0.90f, 8f, clock, KiraWorldVfx.HdrGold, KiraWorldVfx.InkBronze);
                KiraWorldVfx.DrawGroundShadow(new Vector3(head.x, spot.y, head.z), 0.32f, 0.36f);
                KiraWorldVfx.DrawCoin(head, Quaternion.LookRotation(bounceDir) * Quaternion.Euler(42f, 28f, 32f), 0.66f, charge: 0.34f, flash: 0.55f, phase: clock);
                KiraWorldVfx.DrawGlint(head + cam.transform.right * 0.24f + Vector3.up * 0.18f, 0.44f, KiraWorldVfx.HdrBrightGold, roll: 20f, cover: 0.40f, contrast: KiraWorldVfx.InkBronze);
            }

            void DrawLandedCoinDemo(Vector3 gPos, bool armed, bool alerted, float phase)
            {
                KiraWorldVfx.DrawGroundShadow(gPos, 0.34f, 0.48f);
                Vector3 cPos = gPos + Vector3.up * 0.24f;
                KiraWorldVfx.DrawCoin(cPos, Quaternion.Euler(0f, phase * 110f, 0f) * Quaternion.Euler(36f, 0f, 0f), 0.54f,
                    charge: !armed ? 0.18f : alerted ? 1.55f : 0.65f,
                    flash: alerted ? 0.35f : 0.10f,
                    phase: phase,
                    chargeColor: alerted ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrMagenta);
                KiraWorldVfx.DrawGlint(cPos + cam.transform.right * 0.18f + Vector3.up * 0.16f, 0.30f, alerted ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold, roll: 30f, cover: 0.40f, contrast: KiraWorldVfx.InkBronze);

                Vector3 rPos = gPos + Vector3.up * 0.038f;
                if (!armed)
                {
                    KiraWorldVfx.DrawGroundRing(rPos, 0.88f, 0.92f, 0f, phase, KiraWorldVfx.HdrGold, KiraWorldVfx.InkBronze);
                }
                else if (alerted)
                {
                    Color alertCol = KiraWorldVfx.HdrCrimson;
                    alertCol.a = 0.72f;
                    KiraWorldVfx.DrawGroundRing(rPos, 1.25f, 0.92f, 0f, -phase * 1.2f, alertCol, KiraWorldVfx.InkCrimson);
                }
                else
                {
                    Color proxCol = new Color(0.95f, 0.78f, 0.34f, 0.26f);
                    KiraWorldVfx.DrawGroundRing(rPos, 1.38f, 0.96f, 0f, 0f, proxCol, KiraWorldVfx.InkBronze);
                }
            }

            void DrawKitTile(int kIdx)
            {
                Vector3 fwd = Vector3.left;
                switch (kIdx)
                {
                    case 0:
                    {
                        // Kit 0: Q Touch Plant + Stand Lunge Ribbon + Primed Victim + 3D Stand Slash Arc!
                        PlaceMobaCam(spot + fwd * 1.4f, 0.64f);
                        kira.Pose("attack_alternate_1", 0.6f, spot - fwd * 1.4f, Quaternion.LookRotation(fwd), true);
                        stand.Pose("touch_plant", 0.55f, spot + fwd * 1.3f, Quaternion.LookRotation(fwd), true);
                        dummy.Pose("hurt", 0.35f, spot + fwd * 2.7f, Quaternion.LookRotation(-fwd), true);

                        for (int i = 0; i <= 10; i++)
                        {
                            float u = i / 10f;
                            ribbons.PushPoint(200, spot + fwd * Mathf.Lerp(-0.5f, 1.4f, u) + Vector3.up * 1.18f, KiraRibbonStyle.StandMagenta, 0.30f, 0.25f, Color.white, 0.82f, 1.30f, 0.05f);
                            ribbons.StepOnly(0.012f);
                        }
                        ribbons.Draw(0.5f, cam);
                        Vector3 hit = spot + fwd * 2.45f + Vector3.up * 1.12f;
                        explosions.SpawnStandSlash(hit, fwd, 1.65f, 0.26f, -22f, goldTint: false);
                        explosions.StepAndDraw(0.08f, false);
                        KiraWorldVfx.DrawGlint(hit, 1.25f, KiraWorldVfx.HdrBrightGold, -20f, 0.48f, KiraWorldVfx.InkPlum);
                        Vector3 vCenter = spot + fwd * 2.7f + Vector3.up * 1.25f + KiraWorldVfx.CameraRotation * Vector3.back * 0.62f;
                        KiraWorldVfx.DrawSkullSigil(vCenter, KiraWorldVfx.CameraRotation, 0.72f, new Color(1f, 0.9f, 0.55f, 0.96f));
                        for (int n = 0; n < 3; n++)
                        {
                            float a = n * Mathf.PI * 2f / 3f + 0.5f;
                            Vector3 pip = vCenter + (KiraWorldVfx.CameraRotation * Vector3.right * Mathf.Cos(a) + KiraWorldVfx.CameraRotation * Vector3.up * Mathf.Sin(a)) * 0.44f;
                            KiraWorldVfx.DrawGlint(pip, 0.34f, n == 1 ? KiraWorldVfx.HdrMagenta : KiraWorldVfx.HdrBrightGold, a * Mathf.Rad2Deg, 0.58f, KiraWorldVfx.InkPlum);
                        }
                        break;
                    }
                    case 1:
                    {
                        // Kit 1: E Stray Cat 3D Iridescent Bubbles (Hovering + Kicked Fast + Vacuum Shot)
                        PlaceMobaCam(spot + fwd * 1.2f, 0.62f);
                        stand.Pose("bubble_release", 0.5f, spot - fwd * 1.6f, Quaternion.LookRotation(fwd), true);
                        Vector3 b1 = spot + Vector3.up * 0.96f;
                        KiraWorldVfx.DrawBubble3D(b1, Vector3.one * 1.12f, Quaternion.identity, 1.2f, 0.045f, 0f, 0f, new Color(0.76f, 0.95f, 1f, 0.96f));
                        KiraWorldVfx.DrawGroundCaustic(spot, 0.58f, new Color(0.64f, 1.38f, 1.72f, 0.45f));
                        KiraWorldVfx.DrawGroundRing(spot + Vector3.up * 0.036f, 0.64f, 0.88f, 8f, 0.8f, new Color(0.75f, 1.25f, 1.55f, 0.48f), KiraWorldVfx.InkIndigo);
                        Vector3 b2 = spot + fwd * 3.1f + Vector3.forward * 1.1f + Vector3.up * 0.96f;
                        for (int i = 0; i <= 12; i++)
                        {
                            float u = i / 12f;
                            ribbons.PushPoint(304, Vector3.Lerp(b2 - fwd * 2.8f, b2 - fwd * 0.62f, u), KiraRibbonStyle.BubbleAir, 0.17f, 0.26f, Color.white, 0.56f, 1.12f, 0.05f);
                        }
                        ribbons.Draw(1.2f, cam);
                        KiraWorldVfx.DrawBubble3D(b2, new Vector3(1.00f, 1.00f, 1.24f), Quaternion.LookRotation(fwd), 2.4f, 0.025f, 0f, 0.6f, new Color(0.76f, 0.95f, 1f, 0.96f));
                        Vector3 b3 = spot + fwd * 2.8f - Vector3.forward * 1.3f + Vector3.up * 0.96f;
                        for (int i = 0; i <= 10; i++)
                        {
                            float u = i / 10f;
                            ribbons.PushPoint(305, Vector3.Lerp(b3 - fwd * 2.4f, b3 - fwd * 0.62f, u), KiraRibbonStyle.StandMagenta, 0.22f, 0.26f, Color.white, 0.58f, 1.22f, 0.05f);
                        }
                        ribbons.Draw(1.2f, cam);
                        KiraWorldVfx.DrawBubble3D(b3, new Vector3(1.00f, 1.00f, 1.24f), Quaternion.LookRotation(fwd), 3.1f, 0.03f, 1f, 0.6f, new Color(0.85f, 0.54f, 1f, 0.96f), KiraWorldVfx.HdrViolet);
                        break;
                    }
                    case 2:
                    {
                        // Kit 2: D Directional Bomb Detonation (Single-frame Real 3D Volumetric KiraExplosionVfx Peak!)
                        PlaceMobaCam(spot + fwd * 1.4f, 0.76f);
                        kira.Pose("thumb_click", 0.65f, spot - fwd * 1.8f, Quaternion.LookRotation(fwd), true);
                        Vector3 thumb = spot - fwd * 1.4f + Vector3.up * 1.46f;
                        KiraWorldVfx.DrawGlint(thumb, 1.10f, KiraWorldVfx.HdrBrightGold, 20f, 0.55f, KiraWorldVfx.InkPlum);
                        Vector3 blastG = spot + fwd * 2.0f;
                        explosions.SpawnExplosion(blastG + Vector3.up * 0.72f, 2.35f, KiraBlastTier.Medium, directionalDir: fwd, grounded: true);
                        explosions.StepAndDraw(0.16f, false);
                        ribbons.EmitBurstSparks(blastG + Vector3.up * 0.8f, fwd * 0.85f + Vector3.up * 0.5f, 16, 4.5f, 10.5f, 0.6f, 0.11f, 0.45f, 0.28f, 0.45f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, 6f);
                        ribbons.StepAndDraw(0.06f, 0.5f, cam);
                        break;
                    }
                    case 3:
                    {
                        // Kit 3: D Late Volumetric Inked Smoke + Cooling Scorch Crater (single clean frame at t=0.48s!)
                        PlaceMobaCam(spot + fwd * 1.2f, 0.72f);
                        Vector3 blastG = spot + fwd * 1.2f;
                        explosions.SpawnExplosion(blastG + Vector3.up * 0.72f, 2.45f, KiraBlastTier.Heavy, directionalDir: fwd, grounded: true);
                        explosions.StepAndDraw(0.48f, false);
                        break;
                    }
                    case 4:
                    {
                        // Kit 4: F Sheer Heart Attack (Eyes + Heated Treads + Single-Frame Real Volumetric SHA Detonation!)
                        PlaceMobaCam(spot + fwd * 0.8f, 0.72f);
                        Vector3 shaPos = spot - fwd * 1.5f;
                        sha.Pose("walk", 0.3f, shaPos, Quaternion.LookRotation(fwd), true);
                        for (int i = 0; i <= 10; i++)
                        {
                            float u = i / 10f;
                            Vector3 p = shaPos - fwd * Mathf.Lerp(2.2f, 0.25f, u) + Vector3.up * 0.055f;
                            ribbons.PushPoint(500, p - Vector3.forward * 0.25f, KiraRibbonStyle.GoldCoin, 0.095f, 0.28f, new Color(1f, 0.52f, 0.35f, 0.92f), 0.72f, 1.25f, 0.05f);
                            ribbons.PushPoint(501, p + Vector3.forward * 0.25f, KiraRibbonStyle.GoldCoin, 0.095f, 0.28f, new Color(1f, 0.52f, 0.35f, 0.92f), 0.72f, 1.25f, 0.05f);
                        }
                        ribbons.Draw(0.8f, cam);
                        Vector3 eyes = shaPos + fwd * 0.30f + Vector3.up * 0.34f;
                        KiraWorldVfx.DrawGlint(eyes - Vector3.forward * 0.105f, 0.44f, KiraWorldVfx.HdrCrimson, -12f, 0.55f, KiraWorldVfx.InkCrimson);
                        KiraWorldVfx.DrawGlint(eyes + Vector3.forward * 0.105f, 0.44f, KiraWorldVfx.HdrCrimson, 12f, 0.55f, KiraWorldVfx.InkCrimson);
                        KiraWorldVfx.DrawGroundRing(shaPos + Vector3.up * 0.05f, 1.45f, 0.88f, 12f, 1.1f, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkCrimson);
                        Vector3 shaBlast = spot + fwd * 2.5f;
                        explosions.SpawnExplosion(shaBlast + Vector3.up * 0.80f, 2.85f, KiraBlastTier.Heavy, grounded: true);
                        explosions.StepAndDraw(0.20f, false);
                        break;
                    }
                    case 5:
                    {
                        // Kit 5: R Killer Queen Stand Rush Barrage + Forward Push + 3D Stand Slashes
                        PlaceMobaCam(spot + fwd * 1.4f, 0.66f);
                        kira.Pose("barrage_loop", 0.3f, spot - fwd * 1.6f, Quaternion.LookRotation(fwd), true);
                        stand.Pose("spa_04_lp", 0.35f, spot + fwd * 0.80f, Quaternion.LookRotation(fwd), true);
                        dummy.Pose("hurt", 0.5f, spot + fwd * 1.62f, Quaternion.LookRotation(-fwd), true);
                        Vector3 hit = spot + fwd * 1.5f + Vector3.up * 1.08f;
                        KiraWorldVfx.DrawVectorRail(spot + fwd * 1.6f + Vector3.up * 0.06f, spot + fwd * 4.6f + Vector3.up * 0.06f, 0.64f, 0.9f, 0.85f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta);
                        KiraWorldVfx.DrawGroundRing(spot + fwd * 4.6f + Vector3.up * 0.06f, 0.65f, 0.88f, 6f, 0.9f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum);
                        for (int p = 0; p < 6; p++)
                        {
                            float oy = (p - 2.5f) * 0.16f;
                            float oz = ((p & 1) == 0 ? -0.26f : 0.26f);
                            Vector3 s = spot + fwd * 0.4f + Vector3.up * (1.05f + oy) + Vector3.forward * oz;
                            Vector3 e = hit + Vector3.up * (oy * 0.45f) + Vector3.forward * (oz * 0.45f);
                            KiraWorldVfx.DrawStreak(e, s, p < 2 ? 0.30f : 0.19f, (p & 1) == 0 ? KiraWorldVfx.HdrMagenta : KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum, 0.72f);
                        }
                        explosions.SpawnStandSlash(hit, fwd, 1.55f, 0.24f, 22f, goldTint: false);
                        explosions.SpawnStandSlash(hit + Vector3.up * 0.18f, fwd, 1.35f, 0.24f, -35f, goldTint: true);
                        explosions.StepAndDraw(0.08f, false);
                        KiraWorldVfx.DrawImpact(hit, 1.85f, 0.24f, KiraWorldVfx.HdrMagenta, 32f, KiraWorldVfx.InkPlum, 0.68f);
                        break;
                    }
                    case 6:
                    {
                        // Kit 6: T First Bomb Execution (Volumetric Mid-Air Blast + 360 Chevron Rail + Skull Bullseye)
                        PlaceMobaCam(spot + fwd * 2.0f, 0.78f);
                        kira.Pose("thumb_click", 0.55f, spot - fwd * 1.2f, Quaternion.LookRotation(fwd), true);
                        stand.Pose("thumb_click", 0.55f, spot - fwd * 0.3f + Vector3.forward * 0.8f, Quaternion.LookRotation(fwd), true);
                        dummy.Pose("knockback", 0.5f, spot + Vector3.up * 2.4f, Quaternion.LookRotation(-fwd), true);

                        Vector3 airBlast = spot + Vector3.up * 3.0f;
                        explosions.SpawnExplosion(airBlast, 2.35f, KiraBlastTier.Heavy, grounded: false);
                        explosions.StepAndDraw(0.18f, false);

                        Vector3 rStart = spot + Vector3.up * 0.058f;
                        Vector3 rEnd = spot + fwd * 4.6f + Vector3.up * 0.058f;
                        KiraWorldVfx.DrawVectorRail(rStart, rEnd, 0.74f, 1.2f, 0.85f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta);
                        KiraWorldVfx.DrawGroundRing(rStart, 0.72f, 0.86f, 8f, 1.2f, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum);
                        KiraWorldVfx.DrawGroundRing(rEnd, 0.90f, 0.86f, 12f, -1.2f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum);
                        KiraWorldVfx.DrawSkullSigil(rEnd + Vector3.up * 0.015f, Quaternion.Euler(90f, -90f, 0f), 1.18f, new Color(1f, 0.9f, 0.52f, 0.95f));
                        break;
                    }
                    case 7:
                    {
                        // Kit 7: G Bites the Dust (Ornate 12-Hour Fate Clock + Royal-Cosmos Time Vortex + Doom Crown)
                        PlaceMobaCam(spot + fwd * 1.0f, 0.76f);
                        kira.Pose("thumb_click", 0.70f, spot - fwd * 1.8f, Quaternion.LookRotation(fwd), true);
                        dummy.Pose("hurt", 0.4f, spot + fwd * 2.4f, Quaternion.LookRotation(-fwd), true);

                        // Swirling Royal-Cosmos & Antique-Gold Time-Rewind Vortex around Kira
                        Vector3 vxPos = spot - fwd * 1.6f + Vector3.up * 0.08f;
                        KiraWorldVfx.DrawTimeVortex(vxPos, Quaternion.identity, 4.8f, spinTurn: -0.65f, phase: 1.4f, goldCol: KiraWorldVfx.HdrBrightGold, violetCol: KiraWorldVfx.HdrViolet);

                        // Ornate 12-Hour Fate Clock + Echo Pips + Skull Crown on doomed victim
                        Vector3 ckPos = spot + fwd * 2.4f + Vector3.up * 0.055f;
                        KiraWorldVfx.DrawFateClock(ckPos, 1.78f, 0.68f, 1.4f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrViolet);
                        for (int e = 0; e < 3; e++)
                        {
                            float a = (0.20f + e * 0.25f) * Mathf.PI * 2f;
                            Vector3 pip = ckPos + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.48f + Vector3.up * 0.03f;
                            KiraWorldVfx.DrawGlint(pip, 0.72f, KiraWorldVfx.HdrBrightGold, 45f, 0.60f, KiraWorldVfx.InkPlum);
                        }
                        Vector3 crown = spot + fwd * 2.4f + Vector3.up * 2.52f;
                        KiraWorldVfx.DrawSkullSigil(crown, KiraWorldVfx.CameraRotation, 0.72f, new Color(1f, 0.90f, 0.48f, 0.96f));
                        KiraWorldVfx.DrawGlint(crown + KiraWorldVfx.CameraRotation * Vector3.back * 0.08f, 1.05f, KiraWorldVfx.HdrBrightGold, 30f, 0.50f, KiraWorldVfx.InkPlum);
                        break;
                    }
                }
            }

            static void CopyTile(Texture2D src, Texture2D dst, int dstX, int dstY)
            {
                var px = src.GetPixels32();
                for (int i = 0; i < px.Length; i++) px[i].a = 255;
                dst.SetPixels32(dstX, dstY, src.width, src.height, px);
                dst.Apply(false, false);
            }

            public void Dispose()
            {
                KiraWorldVfx.SetPreviewCameraOverride(null);
                KiraWorldVfx.StepLights(10f);
                Shader.SetGlobalFloat(NightShareId, prevNight);
                Shader.SetGlobalFloat(FowEnabledId, prevFow);
                if (sunLight != null)
                {
                    sunLight.intensity = prevSunIntensity;
                    sunLight.color = prevSunColor;
                }
                ribbons?.Dispose();
                explosions?.Dispose();
                kira?.Dispose();
                stand?.Dispose();
                sha?.Dispose();
                dummy?.Dispose();
                if (cam != null) Object.DestroyImmediate(cam.gameObject);
                if (rt != null) Object.DestroyImmediate(rt);
                if (tileTex != null) Object.DestroyImmediate(tileTex);
                if (sheetW != null) Object.DestroyImmediate(sheetW);
                if (sheetKit != null) Object.DestroyImmediate(sheetKit);
            }
        }
    }
}
